import { FaceDetector, FilesetResolver } from '@mediapipe/tasks-vision';
import { useEffect, useRef, useState, type RefObject } from 'react';
import apiClient from '../api/client';
import type { MonitoringEventResponse } from '../types';

interface UseCameraMonitorOptions {
  attemptId: string | undefined;
  enabled: boolean;
  videoRef: RefObject<HTMLVideoElement | null>;
  onSignalRecorded?: (res: MonitoringEventResponse) => void;
}

interface UseCameraMonitorResult {
  cameraState: 'off' | 'initializing' | 'active' | 'error';
  cameraStatusText: string;
  lastSummary: string | null;
}

const DETECTION_INTERVAL_MS = 2000;
const VIOLATION_COOLDOWN_MS = 10000;
const HEARTBEAT_COOLDOWN_MS = 30000;

export function useCameraMonitor({
  attemptId,
  enabled,
  videoRef,
  onSignalRecorded,
}: UseCameraMonitorOptions): UseCameraMonitorResult {
  const [cameraState, setCameraState] = useState<'off' | 'initializing' | 'active' | 'error'>('off');
  const [cameraStatusText, setCameraStatusText] = useState('Camera monitoring disabled');
  const [lastSummary, setLastSummary] = useState<string | null>(null);

  const lastEventTimeRef = useRef<Record<string, number>>({});
  const consecutiveNoFaceRef = useRef(0);
  const callbackRef = useRef(onSignalRecorded);
  callbackRef.current = onSignalRecorded;

  useEffect(() => {
    if (!enabled || !attemptId) {
      setCameraState('off');
      setCameraStatusText('Camera monitoring disabled');
      return;
    }

    let cancelled = false;
    let stream: MediaStream | null = null;
    let detector: FaceDetector | null = null;
    let timerId: number | null = null;

    const canvas = document.createElement('canvas');
    canvas.width = 64;
    canvas.height = 48;
    const ctx = canvas.getContext('2d', { willReadFrequently: true });

    const postCameraSummary = (eventType: string, plainTextSummary: string) => {
      const cooldown = eventType === 'CameraSummary' ? HEARTBEAT_COOLDOWN_MS : VIOLATION_COOLDOWN_MS;
      const now = Date.now();
      const prev = lastEventTimeRef.current[eventType] ?? 0;
      if (now - prev < cooldown) {
        return;
      }
      lastEventTimeRef.current[eventType] = now;
      setLastSummary(plainTextSummary);

      // Strict Privacy Rule: send plain-text detection summaries ONLY (<= 500 chars), never images/blobs.
      const safeDetails = plainTextSummary.slice(0, 500);
      void apiClient
        .post<MonitoringEventResponse>('/api/monitoring/events', {
          attemptId,
          eventType,
          source: 'Camera',
          details: safeDetails,
        })
        .then((res) => {
          if (!cancelled) {
            callbackRef.current?.(res.data);
          }
        })
        .catch(() => {});
    };

    const isFrameObstructed = (video: HTMLVideoElement): boolean => {
      if (!ctx || video.videoWidth === 0 || video.videoHeight === 0) return false;
      ctx.drawImage(video, 0, 0, canvas.width, canvas.height);
      const data = ctx.getImageData(0, 0, canvas.width, canvas.height).data;
      let totalBrightness = 0;
      const pixelCount = data.length / 4;
      for (let i = 0; i < data.length; i += 4) {
        totalBrightness += (data[i] + data[i + 1] + data[i + 2]) / 3;
      }
      const avgBrightness = totalBrightness / pixelCount;
      return avgBrightness < 12;
    };

    const startCameraAndModel = async () => {
      setCameraState('initializing');
      setCameraStatusText('Initializing local BlazeFace monitor...');

      try {
        stream = await navigator.mediaDevices.getUserMedia({
          video: { width: { ideal: 320 }, height: { ideal: 240 }, facingMode: 'user' },
          audio: false,
        });
      } catch {
        if (cancelled) return;
        setCameraState('error');
        setCameraStatusText('Camera unavailable or permission denied');
        postCameraSummary(
          'CameraDisconnected',
          'Camera stream unavailable or permission denied on exam workspace.',
        );
        return;
      }

      if (cancelled) {
        stream.getTracks().forEach((t) => t.stop());
        return;
      }

      const videoEl = videoRef.current;
      if (videoEl) {
        videoEl.srcObject = stream;
        await videoEl.play().catch(() => {});
      }

      const [videoTrack] = stream.getVideoTracks();
      if (videoTrack) {
        videoTrack.addEventListener('ended', () => {
          if (cancelled) return;
          setCameraState('error');
          setCameraStatusText('Camera disconnected');
          postCameraSummary('CameraDisconnected', 'Camera video track disconnected during exam.');
        });
      }

      try {
        const vision = await FilesetResolver.forVisionTasks(
          'https://cdn.jsdelivr.net/npm/@mediapipe/tasks-vision@1.4.0/wasm',
        );
        detector = await FaceDetector.createFromOptions(vision, {
          baseOptions: {
            modelAssetPath:
              'https://storage.googleapis.com/mediapipe-models/face_detector/blaze_face_short_range/float16/1/blaze_face_short_range.tflite',
          },
          runningMode: 'VIDEO',
          minDetectionConfidence: 0.5,
        });
      } catch {
        // Fallback cleanly to liveness & obstruction checks if WASM/model CDN is unreachable
        detector = null;
      }

      if (cancelled) return;

      setCameraState('active');
      setCameraStatusText(
        detector ? 'Local AI face monitor active (no video uploaded)' : 'Local camera liveness monitor active',
      );

      timerId = window.setInterval(() => {
        if (cancelled) return;
        const currentVideo = videoRef.current;
        if (!currentVideo || currentVideo.readyState < 2) return;

        if (isFrameObstructed(currentVideo)) {
          consecutiveNoFaceRef.current = 0;
          postCameraSummary(
            'CameraObstructed',
            'Camera lens appears obstructed or frame is too dark.',
          );
          return;
        }

        if (!detector) {
          postCameraSummary(
            'CameraSummary',
            'Camera stream active and unobstructed (local brightness check).',
          );
          return;
        }

        const result = detector.detectForVideo(currentVideo, performance.now());
        const faceCount = result.detections.length;

        if (faceCount === 0) {
          consecutiveNoFaceRef.current += 1;
          if (consecutiveNoFaceRef.current >= 2) {
            postCameraSummary(
              'CameraNoFace',
              'No face detected in camera frame across consecutive checks.',
            );
          }
        } else if (faceCount > 1) {
          consecutiveNoFaceRef.current = 0;
          postCameraSummary(
            'CameraMultipleFaces',
            `Multiple faces detected (${faceCount} visible in frame).`,
          );
        } else {
          consecutiveNoFaceRef.current = 0;
          postCameraSummary(
            'CameraSummary',
            'Single face visible in frame (1 detected).',
          );
        }
      }, DETECTION_INTERVAL_MS);
    };

    void startCameraAndModel();

    return () => {
      cancelled = true;
      if (timerId !== null) {
        window.clearInterval(timerId);
      }
      if (detector) {
        detector.close();
      }
      if (stream) {
        stream.getTracks().forEach((t) => t.stop());
      }
    };
  }, [attemptId, enabled, videoRef]);

  return {
    cameraState,
    cameraStatusText,
    lastSummary,
  };
}
