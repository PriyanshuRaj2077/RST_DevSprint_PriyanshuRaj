import { useCallback, useEffect, useRef, useState } from 'react';
import apiClient from '../api/client';

export type AudioMonitorStatus = 'unavailable' | 'active';

interface UseAudioMonitorOptions {
  attemptId: string | undefined;
  enabled: boolean;
}

interface UseAudioMonitorResult {
  audioStatus: AudioMonitorStatus;
  audioWarning: string | null;
  dismissAudioWarning: () => void;
}

const SAMPLE_INTERVAL_MS = 500;
const CONSECUTIVE_CHECKS_REQUIRED = 6; // 6 * 500ms = 3s sustained speech
const COOLDOWN_MS = 15000;
const SPEECH_MIN_HZ = 300;
const SPEECH_MAX_HZ = 3400;
const SPEECH_ENERGY_THRESHOLD = 32;

export function useAudioMonitor({
  attemptId,
  enabled,
}: UseAudioMonitorOptions): UseAudioMonitorResult {
  const [audioStatus, setAudioStatus] = useState<AudioMonitorStatus>('unavailable');
  const [audioWarning, setAudioWarning] = useState<string | null>(null);
  const lastReportedAtRef = useRef<number>(0);

  const dismissAudioWarning = useCallback(() => {
    setAudioWarning(null);
  }, []);

  useEffect(() => {
    if (!enabled || !attemptId) {
      return;
    }

    if (
      !navigator.mediaDevices ||
      !navigator.mediaDevices.getUserMedia ||
      typeof AudioContext === 'undefined'
    ) {
      return;
    }

    let cancelled = false;
    let stream: MediaStream | null = null;
    let audioContext: AudioContext | null = null;
    let intervalId: number | null = null;
    let consecutiveSpeechChecks = 0;

    const startAudioMonitor = async () => {
      try {
        stream = await navigator.mediaDevices.getUserMedia({
          audio: { echoCancellation: true, noiseSuppression: true },
          video: false,
        });

        if (cancelled) {
          stream.getTracks().forEach((t) => t.stop());
          return;
        }

        const [audioTrack] = stream.getAudioTracks();
        if (audioTrack) {
          audioTrack.onended = () => {
            if (!cancelled) {
              setAudioStatus('unavailable');
            }
          };
        }

        audioContext = new AudioContext();
        const source = audioContext.createMediaStreamSource(stream);
        const analyser = audioContext.createAnalyser();
        analyser.fftSize = 512;
        source.connect(analyser);

        const binSizeHz = audioContext.sampleRate / analyser.fftSize;
        const lowBin = Math.max(0, Math.floor(SPEECH_MIN_HZ / binSizeHz));
        const highBin = Math.min(
          analyser.frequencyBinCount - 1,
          Math.ceil(SPEECH_MAX_HZ / binSizeHz),
        );
        const frequencyBins = new Uint8Array(analyser.frequencyBinCount);

        setAudioStatus('active');

        intervalId = window.setInterval(() => {
          if (cancelled) return;

          if (audioContext && audioContext.state === 'suspended') {
            void audioContext.resume().catch(() => {});
          }

          analyser.getByteFrequencyData(frequencyBins);

          let sum = 0;
          const binCount = Math.max(1, highBin - lowBin + 1);
          for (let i = lowBin; i <= highBin; i++) {
            sum += frequencyBins[i];
          }
          const avgEnergy = sum / binCount;

          if (avgEnergy > SPEECH_ENERGY_THRESHOLD) {
            consecutiveSpeechChecks += 1;
            if (consecutiveSpeechChecks >= CONSECUTIVE_CHECKS_REQUIRED) {
              consecutiveSpeechChecks = 0;
              const now = Date.now();
              if (now - lastReportedAtRef.current >= COOLDOWN_MS) {
                lastReportedAtRef.current = now;
                setAudioWarning('Sustained voice or ambient noise detected and recorded.');
                void apiClient
                  .post('/api/monitoring/events', {
                    attemptId,
                    eventType: 'AudioNoiseDetected',
                    details: 'Sustained voice/ambient audio detected (3s+)',
                  })
                  .catch(() => {
                    // Best-effort client audio monitoring should never disrupt an active exam.
                  });
              }
            }
          } else {
            consecutiveSpeechChecks = 0;
          }
        }, SAMPLE_INTERVAL_MS);
      } catch {
        if (!cancelled) {
          setAudioStatus('unavailable');
        }
      }
    };

    void startAudioMonitor();

    return () => {
      cancelled = true;
      if (intervalId !== null) {
        window.clearInterval(intervalId);
      }
      if (stream) {
        stream.getTracks().forEach((track) => track.stop());
      }
      if (audioContext) {
        void audioContext.close().catch(() => {});
      }
    };
  }, [attemptId, enabled]);

  return {
    audioStatus: enabled && attemptId ? audioStatus : 'unavailable',
    audioWarning,
    dismissAudioWarning,
  };
}
