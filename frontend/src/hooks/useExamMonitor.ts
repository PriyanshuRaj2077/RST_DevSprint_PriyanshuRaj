import { useCallback, useEffect, useRef, useState } from 'react';
import apiClient from '../api/client';
import type { MonitoringEventResponse, ProctoringPolicyDto } from '../types';

interface UseExamMonitorOptions {
  attemptId: string | undefined;
  enabled: boolean;
  policy: ProctoringPolicyDto;
  onServerAutoFinalized: () => void;
  initialViolationCount?: number;
}

interface UseExamMonitorResult {
  warningMessage: string | null;
  warningCount: number;
  violationCount: number;
  dismissWarning: () => void;
  isFullscreen: boolean;
  enterFullscreen: () => Promise<void>;
}

const EVENT_COOLDOWN_MS = 1500;

export function useExamMonitor({
  attemptId,
  enabled,
  policy,
  onServerAutoFinalized,
  initialViolationCount = 0,
}: UseExamMonitorOptions): UseExamMonitorResult {
  const [warningMessage, setWarningMessage] = useState<string | null>(null);
  const [warningCount, setWarningCount] = useState(0);
  const [violationCount, setViolationCount] = useState(initialViolationCount);
  const [isFullscreen, setIsFullscreen] = useState<boolean>(() => Boolean(document.fullscreenElement));

  const lastSentAtRef = useRef<Record<string, number>>({});
  const onAutoFinalizedRef = useRef(onServerAutoFinalized);

  useEffect(() => {
    onAutoFinalizedRef.current = onServerAutoFinalized;
  }, [onServerAutoFinalized]);

  useEffect(() => {
    setViolationCount(initialViolationCount);
  }, [initialViolationCount]);

  const dismissWarning = useCallback(() => {
    setWarningMessage(null);
  }, []);

  const enterFullscreen = useCallback(async () => {
    try {
      if (!document.fullscreenElement) {
        await document.documentElement.requestFullscreen();
      }
      setIsFullscreen(Boolean(document.fullscreenElement));
    } catch {
      setWarningMessage('Unable to enter fullscreen automatically. Please allow fullscreen in your browser.');
    }
  }, []);

  const recordSignal = useCallback(
    (
      eventType: 'TabSwitch' | 'WindowBlur' | 'FullscreenExit' | 'CopyPaste' | 'ContextMenu',
      message: string,
      details: string,
    ) => {
      if (!enabled || !attemptId) return;

      const now = Date.now();
      const lastSent = lastSentAtRef.current[eventType] ?? 0;
      if (now - lastSent < EVENT_COOLDOWN_MS) {
        return;
      }
      lastSentAtRef.current[eventType] = now;

      setWarningMessage(message);
      setWarningCount((c) => c + 1);

      void apiClient
        .post<MonitoringEventResponse>('/api/monitoring/events', {
          attemptId,
          eventType,
          source: 'Browser',
          details: details.slice(0, 500),
        })
        .then((res) => {
          setViolationCount(res.data.violationCount);
          if (res.data.autoFinalized) {
            onAutoFinalizedRef.current();
          }
        })
        .catch(() => {
          // Monitoring is best-effort and must not disrupt the exam UI.
        });
    },
    [attemptId, enabled],
  );

  useEffect(() => {
    setIsFullscreen(Boolean(document.fullscreenElement));

    if (!enabled || !attemptId) {
      return;
    }

    const handleVisibilityChange = () => {
      if (document.hidden) {
        recordSignal(
          'TabSwitch',
          'Tab switch detected and recorded.',
          'Browser tab became hidden during active exam.',
        );
      }
    };

    const handleWindowBlur = () => {
      recordSignal(
        'WindowBlur',
        'Window focus loss detected and recorded.',
        'Browser window lost focus during active exam.',
      );
    };

    const handleFullscreenChange = () => {
      const active = Boolean(document.fullscreenElement);
      setIsFullscreen(active);
      if (!active) {
        recordSignal(
          'FullscreenExit',
          policy.fullscreenPolicy === 'HardLock'
            ? 'Fullscreen exited. Re-enter fullscreen to unlock questions.'
            : 'Fullscreen mode exited and recorded.',
          'Student exited fullscreen mode.',
        );
      }
    };

    const handleCopyOrPaste = (event: ClipboardEvent) => {
      event.preventDefault();
      recordSignal(
        'CopyPaste',
        'Copy and paste are blocked during this examination.',
        `Blocked ${event.type} action during exam.`,
      );
    };

    const handleContextMenu = (event: MouseEvent) => {
      event.preventDefault();
      recordSignal(
        'ContextMenu',
        'Right-click menu is disabled during this examination.',
        'Blocked contextmenu action during exam.',
      );
    };

    if (policy.trackTabSwitch) {
      document.addEventListener('visibilitychange', handleVisibilityChange);
      window.addEventListener('blur', handleWindowBlur);
    }

    if (policy.fullscreenPolicy !== 'Off') {
      document.addEventListener('fullscreenchange', handleFullscreenChange);
    }

    if (policy.blockCopyPaste) {
      document.addEventListener('copy', handleCopyOrPaste);
      document.addEventListener('paste', handleCopyOrPaste);
      document.addEventListener('contextmenu', handleContextMenu);
    }

    return () => {
      if (policy.trackTabSwitch) {
        document.removeEventListener('visibilitychange', handleVisibilityChange);
        window.removeEventListener('blur', handleWindowBlur);
      }
      if (policy.fullscreenPolicy !== 'Off') {
        document.removeEventListener('fullscreenchange', handleFullscreenChange);
      }
      if (policy.blockCopyPaste) {
        document.removeEventListener('copy', handleCopyOrPaste);
        document.removeEventListener('paste', handleCopyOrPaste);
        document.removeEventListener('contextmenu', handleContextMenu);
      }
    };
  }, [
    attemptId,
    enabled,
    policy.blockCopyPaste,
    policy.fullscreenPolicy,
    policy.trackTabSwitch,
    recordSignal,
  ]);

  return {
    warningMessage,
    warningCount,
    violationCount,
    dismissWarning,
    isFullscreen,
    enterFullscreen,
  };
}
