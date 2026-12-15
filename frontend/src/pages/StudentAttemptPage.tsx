import { useCallback, useEffect, useRef, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import apiClient, { extractErrorMessage } from '../api/client';
import { useCameraMonitor } from '../hooks/useCameraMonitor';
import { useExamMonitor } from '../hooks/useExamMonitor';
import type { AttemptState, MonitoringEventResponse, SubmitAttemptResponse } from '../types';

function formatCountdown(totalSeconds: number): string {
  const safe = Math.max(0, totalSeconds);
  const hours = Math.floor(safe / 3600);
  const mins = Math.floor((safe % 3600) / 60);
  const secs = safe % 60;

  if (hours > 0) {
    return `${String(hours).padStart(2, '0')}:${String(mins).padStart(2, '0')}:${String(secs).padStart(2, '0')}`;
  }
  return `${String(mins).padStart(2, '0')}:${String(secs).padStart(2, '0')}`;
}

export default function StudentAttemptPage() {
  const { attemptId } = useParams<{ attemptId: string }>();
  const [attempt, setAttempt] = useState<AttemptState | null>(null);
  const [answersMap, setAnswersMap] = useState<Record<string, string | null>>({});
  const [currentIndex, setCurrentIndex] = useState(0);
  const [remainingSeconds, setRemainingSeconds] = useState(0);
  const [serverOffsetMs, setServerOffsetMs] = useState(0);
  const [saveIndicator, setSaveIndicator] = useState<'Idle' | 'Saving...' | 'Saved' | 'Finalized'>('Idle');
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [showSubmitModal, setShowSubmitModal] = useState(false);
  const [submitting, setSubmitting] = useState(false);
  const [submitResponse, setSubmitResponse] = useState<SubmitAttemptResponse | null>(null);
  const [violationCount, setViolationCount] = useState(0);

  const expirySyncTriggeredRef = useRef(false);
  const videoRef = useRef<HTMLVideoElement | null>(null);

  const isInProgress = attempt?.status === 'InProgress' && !submitResponse;

  const hydrateFromState = useCallback((state: AttemptState) => {
    setAttempt(state);
    setViolationCount(state.violationCount);
    const map: Record<string, string | null> = {};
    for (const ans of state.savedAnswers) {
      map[ans.questionId] = ans.selectedOptionId;
    }
    setAnswersMap(map);
    const offset = Date.parse(state.serverUtcNow) - Date.now();
    setServerOffsetMs(offset);
    const initialRemaining = Math.max(
      0,
      Math.ceil((Date.parse(state.effectiveDeadlineUtc) - (Date.now() + offset)) / 1000),
    );
    setRemainingSeconds(state.status === 'InProgress' ? initialRemaining : 0);
    if (state.status !== 'InProgress') {
      setSaveIndicator('Finalized');
    }
  }, []);

  const fetchState = useCallback(async () => {
    if (!attemptId) return;
    const res = await apiClient.get<AttemptState>(`/api/attempts/${attemptId}/state`);
    hydrateFromState(res.data);
  }, [attemptId, hydrateFromState]);

  const handleSignalRecorded = useCallback(
    (res: MonitoringEventResponse) => {
      setViolationCount(res.violationCount);
      if (res.autoFinalized) {
        setSaveIndicator('Finalized');
        setError('Maximum proctoring violation limit reached. Your examination was automatically submitted.');
        if (document.fullscreenElement) {
          void document.exitFullscreen().catch(() => {});
        }
        void fetchState().catch(() => {});
      }
    },
    [fetchState],
  );

  const {
    warningMessage,
    warningCount,
    dismissWarning,
    isFullscreen,
    enterFullscreen,
  } = useExamMonitor({
    attemptId,
    enabled: Boolean(isInProgress),
    fullscreenPolicy: attempt?.proctoring.fullscreenPolicy ?? 'WarnOnly',
    trackTabSwitch: attempt?.proctoring.trackTabSwitch ?? true,
    blockCopyPaste: attempt?.proctoring.blockCopyPaste ?? true,
    onSignalRecorded: handleSignalRecorded,
  });

  const { cameraState, cameraStatusText, lastSummary } = useCameraMonitor({
    attemptId,
    enabled: Boolean(isInProgress && attempt?.proctoring.enableCameraMonitoring),
    videoRef,
    onSignalRecorded: handleSignalRecorded,
  });

  useEffect(() => {
    if (!attemptId) return;
    let cancelled = false;

    apiClient
      .get<AttemptState>(`/api/attempts/${attemptId}/state`)
      .then((res) => {
        if (!cancelled) {
          hydrateFromState(res.data);
          setError(null);
        }
      })
      .catch((err) => {
        if (!cancelled) setError(extractErrorMessage(err, 'Failed to load examination attempt.'));
      })
      .finally(() => {
        if (!cancelled) setLoading(false);
      });

    return () => {
      cancelled = true;
    };
  }, [attemptId, hydrateFromState]);

  useEffect(() => {
    if (!attempt || attempt.status !== 'InProgress' || submitResponse) {
      return;
    }

    const deadlineMs = Date.parse(attempt.effectiveDeadlineUtc);

    const tick = () => {
      const serverNowMs = Date.now() + serverOffsetMs;
      const secs = Math.max(0, Math.ceil((deadlineMs - serverNowMs) / 1000));
      setRemainingSeconds(secs);

      if (secs <= 0 && !expirySyncTriggeredRef.current) {
        expirySyncTriggeredRef.current = true;
        void fetchState().catch(() => {});
      }
    };

    tick();
    const interval = window.setInterval(tick, 1000);
    return () => window.clearInterval(interval);
  }, [attempt, serverOffsetMs, submitResponse, fetchState]);

  const handleSelectOption = async (questionId: string, optionId: string) => {
    if (!attemptId || !isInProgress) return;

    setAnswersMap((prev) => ({ ...prev, [questionId]: optionId }));
    setSaveIndicator('Saving...');
    setError(null);

    try {
      await apiClient.put(`/api/attempts/${attemptId}/answers`, {
        questionId,
        selectedOptionId: optionId,
      });
      setSaveIndicator('Saved');
    } catch (err: unknown) {
      const status = (err as { response?: { status?: number } })?.response?.status;
      if (status === 409) {
        setSaveIndicator('Finalized');
        setError(extractErrorMessage(err, 'Time expired. Attempt has been automatically finalized.'));
        await fetchState().catch(() => {});
      } else {
        setSaveIndicator('Idle');
        setError(extractErrorMessage(err, 'Failed to save answer.'));
      }
    }
  };

  const handleConfirmSubmit = async () => {
    if (!attemptId) return;
    setSubmitting(true);
    setError(null);

    try {
      const res = await apiClient.post<SubmitAttemptResponse>(`/api/attempts/${attemptId}/submit`);
      setSubmitResponse(res.data);
      setShowSubmitModal(false);
      setSaveIndicator('Finalized');
      if (document.fullscreenElement) {
        await document.exitFullscreen().catch(() => {});
      }
      await fetchState().catch(() => {});
    } catch (err) {
      setShowSubmitModal(false);
      setError(extractErrorMessage(err, 'Unable to submit examination.'));
      await fetchState().catch(() => {});
    } finally {
      setSubmitting(false);
    }
  };

  if (loading) {
    return (
      <div className="page-shell">
        <div className="card loading-card">Restoring examination workspace...</div>
      </div>
    );
  }

  if (!attempt) {
    return (
      <div className="page-shell">
        <div className="alert alert-error">{error || 'Examination attempt not found.'}</div>
        <Link to="/student/exams" className="btn btn-secondary">
          Back to My Exams
        </Link>
      </div>
    );
  }

  const questions = attempt.questions;
  const currentQuestion = questions[currentIndex];
  const answeredCount = questions.filter((q) => Boolean(answersMap[q.id])).length;
  const unansweredCount = questions.length - answeredCount;
  const isTimerWarning = remainingSeconds <= 120;
  const isHardLockBlocked =
    isInProgress && attempt.proctoring.fullscreenPolicy === 'HardLock' && !isFullscreen;

  return (
    <div className="page-shell">
      <div className="card exam-timer-bar">
        <div className="exam-bar-left">
          <h1 className="card-title">{attempt.examTitle}</h1>
          {attempt.instructions && <p className="caption">{attempt.instructions}</p>}
        </div>

        <div className="exam-bar-right">
          {isInProgress && attempt.proctoring.fullscreenPolicy !== 'Off' && !isFullscreen && (
            <button type="button" className="btn btn-tertiary btn-sm" onClick={() => void enterFullscreen()}>
              Enter Fullscreen
            </button>
          )}

          <span className={`badge ${violationCount > 0 || warningCount > 0 ? 'badge-warning' : 'badge-neutral'}`}>
            Violations: {violationCount}
            {attempt.proctoring.maxViolationsBeforeAutoSubmit
              ? ` / ${attempt.proctoring.maxViolationsBeforeAutoSubmit}`
              : ''}
          </span>

          <div className={`timer-pill ${isTimerWarning ? 'timer-warning' : ''}`}>
            <span>Time Left</span>
            <strong>{formatCountdown(remainingSeconds)}</strong>
          </div>

          {isInProgress && (
            <button
              type="button"
              className="btn btn-primary btn-sm"
              onClick={() => setShowSubmitModal(true)}
            >
              Submit Exam
            </button>
          )}
        </div>
      </div>

      {warningMessage && isInProgress && (
        <div className="alert alert-warning warning-toast" role="status">
          <span>{warningMessage}</span>
          <button type="button" className="btn btn-tertiary btn-sm" onClick={dismissWarning}>
            Dismiss
          </button>
        </div>
      )}

      {error && <div className="alert alert-error">{error}</div>}

      {isHardLockBlocked && (
        <div className="card hardlock-banner stack-sm" role="alert">
          <div className="card-header-row">
            <div>
              <h2 className="card-title">Fullscreen Required (HardLock Policy)</h2>
              <p className="muted-text">
                This examination requires fullscreen mode before you can view or answer questions.
              </p>
            </div>
            <button type="button" className="btn btn-primary" onClick={() => void enterFullscreen()}>
              Re-enter Fullscreen
            </button>
          </div>
        </div>
      )}

      {(submitResponse || attempt.status !== 'InProgress') && (
        <div className="card card-pale stack-md">
          <div className="card-header-row">
            <h2 className="card-title">Examination Finalized</h2>
            <span className="badge badge-positive">{submitResponse?.status ?? attempt.status}</span>
          </div>
          <p className="muted-text">
            Your answers are locked and recorded on the server.
          </p>

          {submitResponse?.resultsPublished && submitResponse.result && (
            <div className="metrics-grid">
              <div className="card metric-card">
                <span className="metric-label">Score</span>
                <strong className="metric-value">
                  {submitResponse.result.score} / {submitResponse.result.totalMarks}
                </strong>
              </div>
              <div className="card metric-card">
                <span className="metric-label">Percentage</span>
                <strong className="metric-value">{submitResponse.result.percentage}%</strong>
              </div>
              <div className="card metric-card">
                <span className="metric-label">Outcome</span>
                <strong className="metric-value">
                  {submitResponse.result.isPassed ? 'Passed' : 'Failed'}
                </strong>
              </div>
            </div>
          )}

          <div className="actions-cell">
            <Link to="/student/results" className="btn btn-primary">
              View My Results
            </Link>
            <Link to="/student/exams" className="btn btn-secondary">
              Back to My Exams
            </Link>
          </div>
        </div>
      )}

      {currentQuestion && (
        <div className="attempt-workspace-grid">
          <section className="card stack-md">
            <div className="card-header-row">
              <div className="question-meta">
                <span className="badge badge-neutral">
                  Question {currentIndex + 1} of {questions.length}
                </span>
                <span className="badge badge-neutral">{currentQuestion.difficulty}</span>
                <span className="badge badge-positive">{currentQuestion.marks} marks</span>
              </div>
              <span className={`save-indicator ${saveIndicator === 'Saved' ? 'saved' : ''}`}>
                {saveIndicator === 'Idle' ? 'Auto-save ready' : saveIndicator}
              </span>
            </div>

            <h2 className="question-prompt">{currentQuestion.text}</h2>

            <div className="attempt-options-list">
              {currentQuestion.options
                .slice()
                .sort((a, b) => a.orderIndex - b.orderIndex)
                .map((opt, idx) => {
                  const isSelected = answersMap[currentQuestion.id] === opt.id;
                  const letter = String.fromCharCode(65 + idx);
                  return (
                    <button
                      key={opt.id}
                      type="button"
                      disabled={!isInProgress || isHardLockBlocked}
                      className={`attempt-option-card ${isSelected ? 'selected' : ''}`}
                      onClick={() => void handleSelectOption(currentQuestion.id, opt.id)}
                    >
                      <span className="option-letter">{letter}</span>
                      <span className="option-label-text">{opt.optionText}</span>
                    </button>
                  );
                })}
            </div>

            <div className="attempt-nav-row">
              <button
                type="button"
                className="btn btn-secondary"
                disabled={currentIndex === 0}
                onClick={() => setCurrentIndex((i) => Math.max(0, i - 1))}
              >
                Previous
              </button>
              <button
                type="button"
                className="btn btn-secondary"
                disabled={currentIndex >= questions.length - 1}
                onClick={() => setCurrentIndex((i) => Math.min(questions.length - 1, i + 1))}
              >
                Next
              </button>
            </div>
          </section>

          <aside className="card stack-md palette-sidebar">
            <div className="stack-sm">
              <h2 className="card-title">Question Palette</h2>
              <p className="caption">
                Answered {answeredCount} of {questions.length} ({unansweredCount} remaining)
              </p>
            </div>

            <div className="palette-grid">
              {questions.map((q, idx) => {
                const isCurrent = idx === currentIndex;
                const isAnswered = Boolean(answersMap[q.id]);
                const stateClass = isCurrent
                  ? 'palette-current'
                  : isAnswered
                    ? 'palette-answered'
                    : 'palette-unanswered';

                return (
                  <button
                    key={q.id}
                    type="button"
                    className={`palette-btn ${stateClass}`}
                    onClick={() => setCurrentIndex(idx)}
                  >
                    {idx + 1}
                  </button>
                );
              })}
            </div>

            <div className="palette-legend">
              <span className="legend-item">
                <span className="legend-dot palette-current" /> Current
              </span>
              <span className="legend-item">
                <span className="legend-dot palette-answered" /> Answered
              </span>
              <span className="legend-item">
                <span className="legend-dot palette-unanswered" /> Unanswered
              </span>
            </div>

            {attempt.proctoring.enableCameraMonitoring && (
              <div className="camera-monitor-box stack-sm">
                <div className="card-header-row">
                  <span className="strong-cell">Local AI Camera Monitor</span>
                  <span className={`badge ${cameraState === 'active' ? 'badge-positive' : 'badge-warning'}`}>
                    {cameraState}
                  </span>
                </div>
                <video
                  ref={videoRef}
                  muted
                  playsInline
                  autoPlay
                  className="camera-preview-video"
                />
                <span className="caption">{cameraStatusText}</span>
                {lastSummary && <span className="caption">Last summary: {lastSummary}</span>}
              </div>
            )}
          </aside>
        </div>
      )}

      {showSubmitModal && (
        <div className="modal-backdrop" role="dialog" aria-modal="true" aria-labelledby="submit-modal-title">
          <div className="card modal-card stack-md">
            <h2 id="submit-modal-title" className="card-title">Submit Examination?</h2>
            <p className="muted-text">
              You have answered <strong>{answeredCount} of {questions.length}</strong> questions.
            </p>
            {unansweredCount > 0 && (
              <div className="alert alert-warning">
                You still have {unansweredCount} unanswered question{unansweredCount > 1 ? 's' : ''}. Submitting will permanently finalize your attempt.
              </div>
            )}
            <div className="modal-actions">
              <button
                type="button"
                className="btn btn-secondary"
                disabled={submitting}
                onClick={() => setShowSubmitModal(false)}
              >
                Continue Exam
              </button>
              <button
                type="button"
                className="btn btn-primary"
                disabled={submitting}
                onClick={() => void handleConfirmSubmit()}
              >
                {submitting ? 'Submitting...' : 'Confirm Submit'}
              </button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
