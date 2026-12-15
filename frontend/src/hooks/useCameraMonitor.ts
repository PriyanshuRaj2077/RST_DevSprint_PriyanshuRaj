import { useCallback, useEffect, useRef, useState } from 'react';
import { FilesetResolver, FaceDetector } from '@mediapipe/tasks-vision';
import apiClient from '../api/client';
import type { MonitoringEventResponse } from '../types';

export type CameraMonitorStatus = 'initializing' | 'active' | 'denied' | 'disconnected' | 'warning';

interface UseCameraMonitorOptions {
  attemptId: string | undefined;
  enabled: boolean;
  onServerAutoFinalized: () => void;
  onCameraWarning: (msg: string) => void;
}

interface UseCameraMonitorResult {
  videoRef: React.RefObject<HTMLVideoElement | null>;
  cameraStatus: CameraMonitorStatus;
  lastSummary: string;
  retryCamera: () => void;
}

const CHECK_INTERVAL_MS = 6000;
const EVENT_COOLDOWN_MS = 12000;
const SUMMARY_INTERVAL_MS = 60000;

export function useCameraMonitor({
  attemptId,
  enabled,
  onServerAutoFinalized,
  onCameraWarning,
}: UseCameraMonitorOptions): UseCameraMonitorResult {
  const videoRef = useRef<HTMLVideoElement | null>(null);
  const [cameraStatus, setCameraStatus] = useState<CameraMonitorStatus>('initializing');
  const [lastSummary, setLastSummary] = useState('Initializing webcam...');
  const [retryNonce, setRetryNonce] = useState(0);

  const onAutoFinalizedRef = useRef(onServerAutoFinalized);
  const onCameraWarningRef = useRef(onCameraWarning);
  const lastSentByTypeRef = useRef<Record<string, number>>({});
  const lastSummarySentAtRef = useRef<number>(0);

  useEffect(() => {
    onAutoFinalizedRef.current = onServerAutoFinalized;
  }, [onServerAutoFinalized]);

  useEffect(() => {
    onCameraWarningRef.current = onCameraWarning;
  }, [onCameraWarning]);

  const retryCamera = useCallback(() => {
    setCameraStatus('initializing');
    setLastSummary('Reconnecting webcam...');
    setRetryNonce((n) => n + 1);
  }, []);

  const postCameraEvent = useCallback(
    async (
      eventType:
        | 'CameraNoFace'
        | 'CameraMultipleFaces'
        | 'CameraObstructed'
        | 'CameraDisconnected'
        | 'CameraSummary',
      details: string,
      cooldownMs = EVENT_COOLDOWN_MS,
    ) => {
      if (!attemptId) return;

      const now = Date.now();
      const lastSent = lastSentByTypeRef.current[eventType] ?? 0;
      if (now - lastSent < cooldownMs) {
        return;
      }
      lastSentByTypeRef.current[eventType] = now;

      try {
        const res = await apiClient.post<MonitoringEventResponse>('/api/monitoring/events', {
          attemptId,
          eventType,
          source: 'Camera',
          details: details.slice(0, 500),
        });

        if (res.data.autoFinalized) {
          onAutoFinalizedRef.current();
        }
      } catch {
        // Best-effort camera text-summary logging should never break the active exam.
      }
    },
    [attemptId],
  );

  useEffect(() => {
    if (!enabled || !attemptId) {
      return;
    }

    let cancelled = false;
    let stream: MediaStream | null = null;
    let detector: FaceDetector | null = null;
    let offlineFallbackLogged = false;
    let consecutiveNoFace = 0;
    let intervalId: number | null = null;

    const canvas = document.createElement('canvas');
    canvas.width = 160;
    canvas.height = 120;
    const ctx = canvas.getContext('2d', { willReadFrequently: true });

    const analyzeFrame = () => {
      if (cancelled || !ctx) return;
      const videoEl = videoRef.current;
      if (!videoEl || videoEl.readyState < 2 || videoEl.videoWidth === 0) {
        return;
      }

      ctx.drawImage(videoEl, 0, 0, canvas.width, canvas.height);
      const { data } = ctx.getImageData(0, 0, canvas.width, canvas.height);

      let sum = 0;
      let sumSq = 0;
      const pixelCount = data.length / 4;
      for (let i = 0; i < data.length; i += 4) {
        const luma = 0.299 * data[i] + 0.587 * data[i + 1] + 0.114 * data[i + 2];
        sum += luma;
        sumSq += luma * luma;
      }

      const avgLuma = sum / pixelCount;
      const variance = sumSq / pixelCount - avgLuma * avgLuma;

      if (avgLuma < 18 || variance < 10) {
        consecutiveNoFace = 0;
        const msg = 'Camera lens appears covered or pitch dark.';
        setCameraStatus('warning');
        setLastSummary(msg);
        onCameraWarningRef.current(msg);
        void postCameraEvent('CameraObstructed', msg);
        return;
      }

      if (detector) {
        try {
          const result = detector.detectForVideo(videoEl, performance.now());
          const count = result.detections.length;

          if (count === 0) {
            consecutiveNoFace += 1;
            if (consecutiveNoFace >= 2) {
              const msg = 'No face detected in webcam frame for consecutive checks.';
              setCameraStatus('warning');
              setLastSummary(msg);
              onCameraWarningRef.current('No face detected in webcam frame.');
              void postCameraEvent('CameraNoFace', msg);
            } else {
              setLastSummary('Checking face presence...');
            }
          } else if (count > 1) {
            consecutiveNoFace = 0;
            const msg = `Multiple faces detected (${count} faces visible in webcam frame).`;
            setCameraStatus('warning');
            setLastSummary(msg);
            onCameraWarningRef.current(msg);
            void postCameraEvent('CameraMultipleFaces', msg);
          } else {
            consecutiveNoFace = 0;
            setCameraStatus('active');
            setLastSummary('1 face detected (Normal)');

            const now = Date.now();
            if (now - lastSummarySentAtRef.current >= SUMMARY_INTERVAL_MS) {
              lastSummarySentAtRef.current = now;
              void postCameraEvent(
                'CameraSummary',
                'Periodic camera check: 1 face detected normally.',
                SUMMARY_INTERVAL_MS,
              );
            }
          }
          return;
        } catch {
          // Fall through cleanly if MediaPipe frame analysis encounters a runtime issue.
        }
      }

      setCameraStatus('active');
      setLastSummary('Camera active; basic lens-obstruction monitoring enabled (offline fallback).');
    };

    const startCameraMonitor = async () => {
      setCameraStatus('initializing');
      setLastSummary('Requesting camera permission...');

      if (!navigator.mediaDevices || !navigator.mediaDevices.getUserMedia) {
        if (cancelled) return;
        const msg = 'Webcam permission denied or stream disconnected.';
        setCameraStatus('denied');
        setLastSummary(msg);
        onCameraWarningRef.current(msg);
        void postCameraEvent('CameraDisconnected', msg);
        return;
      }

      try {
        stream = await navigator.mediaDevices.getUserMedia({
          video: { width: 320, height: 240, facingMode: 'user' },
          audio: false,
        });

        if (cancelled) {
          stream.getTracks().forEach((t) => t.stop());
          return;
        }

        const [videoTrack] = stream.getVideoTracks();
        if (videoTrack) {
          videoTrack.onended = () => {
            if (cancelled) return;
            const msg = 'Webcam permission denied or stream disconnected.';
            setCameraStatus('disconnected');
            setLastSummary(msg);
            onCameraWarningRef.current(msg);
            void postCameraEvent('CameraDisconnected', msg);
          };
        }

        if (videoRef.current) {
          videoRef.current.srcObject = stream;
          await videoRef.current.play().catch(() => {});
        }

        setCameraStatus('active');
        setLastSummary('Camera active. Loading local face detector...');

        try {
          const vision = await FilesetResolver.forVisionTasks(
            'https://cdn.jsdelivr.net/npm/@mediapipe/tasks-vision/wasm',
          );
          const created = await FaceDetector.createFromOptions(vision, {
            baseOptions: {
              modelAssetPath:
                'https://storage.googleapis.com/mediapipe-models/face_detector/blaze_face_short_range/float16/1/blaze_face_short_range.tflite',
            },
            runningMode: 'VIDEO',
            minDetectionConfidence: 0.5,
          });

          if (cancelled) {
            created.close();
            return;
          }
          detector = created;
          setLastSummary('Local AI camera monitor active');
        } catch {
          if (!cancelled && !offlineFallbackLogged) {
            offlineFallbackLogged = true;
            const fallbackMsg =
              'Camera active; basic lens-obstruction monitoring enabled (offline fallback).';
            setLastSummary(fallbackMsg);
            void postCameraEvent('CameraSummary', fallbackMsg);
          }
        }

        if (!cancelled) {
          intervalId = window.setInterval(analyzeFrame, CHECK_INTERVAL_MS);
        }
      } catch {
        if (cancelled) return;
        const msg = 'Webcam permission denied or stream disconnected.';
        setCameraStatus('denied');
        setLastSummary(msg);
        onCameraWarningRef.current(msg);
        void postCameraEvent('CameraDisconnected', msg);
      }
    };

    void startCameraMonitor();

    const videoElForCleanup = videoRef.current;

    return () => {
      cancelled = true;
      if (intervalId !== null) {
        window.clearInterval(intervalId);
      }
      if (detector) {
        try {
          detector.close();
        } catch {
          // Ignore close errors during unmount.
        }
      }
      if (stream) {
        stream.getTracks().forEach((track) => track.stop());
      }
      if (videoElForCleanup && videoElForCleanup.srcObject) {
        videoElForCleanup.srcObject = null;
      }
    };
  }, [attemptId, enabled, postCameraEvent, retryNonce]);

  return {
    videoRef,
    cameraStatus,
    lastSummary,
    retryCamera,
  };
}
