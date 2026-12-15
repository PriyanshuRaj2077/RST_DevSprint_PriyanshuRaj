import { useCallback, useEffect, useRef, useState } from 'react';
import apiClient from '../api/client';
import type { FullscreenPolicy, MonitoringEventResponse } from '../types';

interface UseExamMonitorOptions {
  attemptId: string | undefined;
  enabled: boolean;
  fullscreenPolicy?: FullscreenPolicy;
  trackTabSwitch?: boolean;
  blockCopyPaste?: boolean;
  onSignalRecorded?: (res: MonitoringEventResponse) => void;
}

interface UseExamMonitorResult {
  warningMessage: string | null;
  warningCount: number;
  dismissWarning: () => void;
  isFullscreen: boolean;
  enterFullscreen: () => Promise<void>;
}

const COOLDOWN_MS = 1500;

export function useExamMonitor({
  attemptId,
  enabled,
  fullscreenPolicy = 'WarnOnly',
  trackTabSwitch = true,
  blockCopyPaste = true,
  onSignalRecorded,
}: UseExamMonitorOptions): UseExamMonitorResult {
  const [warningMessage, setWarningMessage] = useState<string | null>(null);
  const [warningCount, setWarningCount] = useState(0);
  const [isFullscreen, setIsFullscreen] = useState<boolean>(() => Boolean(document.fullscreenElement));
  const lastFiredRef = useRef<Record<string, number>>({});
  const callbackRef = useRef(onSignalRecorded);
  callbackRef.current = onSignalRecorded;

  const dismissWarning = useCallback(() => {
    setWarningMessage(null);
  }, []);

  const enterFullscreen = useCallback(async () => {
    try {
      if (!document.fullscreenElement) {
        await document.documentElement.requestFullscreen();
      }
      setIsFullscreen(true);
    } catch {
      // Browser may block fullscreen outside direct user gestures
    }
  }, []);

  useEffect(() => {
    if (!enabled || !attemptId) {
      return;
    }

    let cancelled = false;

    const logSignal = (eventType: string, message: string, details?: string) => {
      const now = Date.now();
      const last = lastFiredRef.current[eventType] ?? 0;
      if (now - last < COOLDOWN_MS) {
        return;
      }
      lastFiredRef.current[eventType] = now;

      setWarningMessage(message);
      setWarningCount((prev) => prev + 1);

      void apiClient
        .post<MonitoringEventResponse>('/api/monitoring/events', {
          attemptId,
          eventType,
          source: 'Browser',
          details,
        })
        .then((res) => {
          if (!cancelled) {
            callbackRef.current?.(res.data);
          }
        })
        .catch(() => {
          if (cancelled) return;
        });
    };

    const handleVisibilityChange = () => {
      if (trackTabSwitch && document.hidden) {
        logSignal(
          'TabSwitch',
          'Tab switch detected. This activity has been logged for review.',
          'Document visibility became hidden.',
        );
      }
    };

    const handleWindowBlur = () => {
      if (trackTabSwitch) {
        logSignal(
          'WindowBlur',
          'Window focus lost. Please keep your focus inside the exam window.',
          'Browser window lost focus.',
        );
      }
    };

    const handleFullscreenChange = () => {
      const active = Boolean(document.fullscreenElement);
      setIsFullscreen(active);
      if (!active && fullscreenPolicy !== 'Off') {
        logSignal(
          'FullscreenExit',
          fullscreenPolicy === 'HardLock'
            ? 'Fullscreen mode is locked for this exam. Please re-enter fullscreen to continue.'
            : 'Fullscreen mode exited. Please re-enter fullscreen to avoid review flags.',
          `Fullscreen exited (policy: ${fullscreenPolicy}).`,
        );
      }
    };

    const handleCopyOrPaste = (event: ClipboardEvent) => {
      if (!blockCopyPaste) return;
      event.preventDefault();
      logSignal(
        'CopyPaste',
        'Copy and paste are disabled during the examination. This attempt was logged.',
        `Clipboard ${event.type} blocked.`,
      );
    };

    const handleContextMenu = (event: MouseEvent) => {
      if (!blockCopyPaste) return;
      event.preventDefault();
      logSignal(
        'ContextMenu',
        'Right-click context menu is disabled during the examination.',
        'Context menu blocked.',
      );
    };

    if (trackTabSwitch) {
      document.addEventListener('visibilitychange', handleVisibilityChange);
      window.addEventListener('blur', handleWindowBlur);
    }
    if (fullscreenPolicy !== 'Off') {
      document.addEventListener('fullscreenchange', handleFullscreenChange);
    }
    if (blockCopyPaste) {
      document.addEventListener('copy', handleCopyOrPaste);
      document.addEventListener('paste', handleCopyOrPaste);
      document.addEventListener('contextmenu', handleContextMenu);
    }

    return () => {
      cancelled = true;
      document.removeEventListener('visibilitychange', handleVisibilityChange);
      window.removeEventListener('blur', handleWindowBlur);
      document.removeEventListener('fullscreenchange', handleFullscreenChange);
      document.removeEventListener('copy', handleCopyOrPaste);
      document.removeEventListener('paste', handleCopyOrPaste);
      document.removeEventListener('contextmenu', handleContextMenu);
    };
  }, [attemptId, enabled, fullscreenPolicy, trackTabSwitch, blockCopyPaste]);

  return {
    warningMessage,
    warningCount,
    dismissWarning,
    isFullscreen,
    enterFullscreen,
  };
}
