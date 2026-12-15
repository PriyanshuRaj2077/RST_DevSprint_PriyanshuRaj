import { useCallback, useEffect, useRef, useState } from 'react';
import apiClient from '../api/client';

interface UseExamMonitorOptions {
  attemptId: string | undefined;
  enabled: boolean;
}

interface UseExamMonitorResult {
  warningMessage: string | null;
  warningCount: number;
  dismissWarning: () => void;
  isFullscreen: boolean;
  enterFullscreen: () => Promise<void>;
}

const COOLDOWN_MS = 1500;

export function useExamMonitor({ attemptId, enabled }: UseExamMonitorOptions): UseExamMonitorResult {
  const [warningMessage, setWarningMessage] = useState<string | null>(null);
  const [warningCount, setWarningCount] = useState(0);
  const [isFullscreen, setIsFullscreen] = useState<boolean>(() => Boolean(document.fullscreenElement));
  const lastFiredRef = useRef<Record<string, number>>({});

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
        .post('/api/monitoring/events', {
          attemptId,
          eventType,
          details,
        })
        .catch(() => {
          if (cancelled) return;
        });
    };

    const handleVisibilityChange = () => {
      if (document.hidden) {
        logSignal(
          'TabSwitch',
          'Tab switch detected. This activity has been logged for review.',
          'Document visibility became hidden.',
        );
      }
    };

    const handleWindowBlur = () => {
      logSignal(
        'WindowBlur',
        'Window focus lost. Please keep your focus inside the exam window.',
        'Browser window lost focus.',
      );
    };

    const handleFullscreenChange = () => {
      const active = Boolean(document.fullscreenElement);
      setIsFullscreen(active);
      if (!active) {
        logSignal(
          'FullscreenExit',
          'Fullscreen mode exited. Please re-enter fullscreen to avoid review flags.',
          'Fullscreen exited during active attempt.',
        );
      }
    };

    const handleCopyOrPaste = (event: ClipboardEvent) => {
      event.preventDefault();
      logSignal(
        'CopyPaste',
        'Copy and paste are disabled during the examination. This attempt was logged.',
        `Clipboard ${event.type} blocked.`,
      );
    };

    const handleContextMenu = (event: MouseEvent) => {
      event.preventDefault();
      logSignal(
        'ContextMenu',
        'Right-click context menu is disabled during the examination.',
        'Context menu blocked.',
      );
    };

    document.addEventListener('visibilitychange', handleVisibilityChange);
    window.addEventListener('blur', handleWindowBlur);
    document.addEventListener('fullscreenchange', handleFullscreenChange);
    document.addEventListener('copy', handleCopyOrPaste);
    document.addEventListener('paste', handleCopyOrPaste);
    document.addEventListener('contextmenu', handleContextMenu);

    return () => {
      cancelled = true;
      document.removeEventListener('visibilitychange', handleVisibilityChange);
      window.removeEventListener('blur', handleWindowBlur);
      document.removeEventListener('fullscreenchange', handleFullscreenChange);
      document.removeEventListener('copy', handleCopyOrPaste);
      document.removeEventListener('paste', handleCopyOrPaste);
      document.removeEventListener('contextmenu', handleContextMenu);
    };
  }, [attemptId, enabled]);

  return {
    warningMessage,
    warningCount,
    dismissWarning,
    isFullscreen,
    enterFullscreen,
  };
}
