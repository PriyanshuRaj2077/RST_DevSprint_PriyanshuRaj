import { useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import apiClient, { extractErrorMessage } from '../api/client';
import type { AttemptState, StudentExamListItem } from '../types';

export default function StudentExamsPage() {
  const navigate = useNavigate();
  const [exams, setExams] = useState<StudentExamListItem[]>([]);
  const [loading, setLoading] = useState(true);
  const [startingExamId, setStartingExamId] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    let cancelled = false;
    apiClient
      .get<StudentExamListItem[]>('/api/student/exams')
      .then((res) => {
        if (!cancelled) {
          setExams(res.data);
          setError(null);
        }
      })
      .catch((err) => {
        if (!cancelled) setError(extractErrorMessage(err, 'Failed to load assigned examinations.'));
      })
      .finally(() => {
        if (!cancelled) setLoading(false);
      });

    return () => {
      cancelled = true;
    };
  }, []);

  const handleStartOrResume = async (exam: StudentExamListItem) => {
    setError(null);
    setStartingExamId(exam.examId);

    try {
      if (exam.proctoringPolicy.fullscreenPolicy !== 'Off') {
        void document.documentElement.requestFullscreen().catch(() => {});
      }

      const res = await apiClient.post<AttemptState>(`/api/attempts/start/${exam.examId}`);
      navigate(`/student/attempt/${res.data.attemptId}`);
    } catch (err) {
      setError(extractErrorMessage(err, 'Unable to start examination.'));
    } finally {
      setStartingExamId(null);
    }
  };

  const getStatusBadgeClass = (status: StudentExamListItem['windowStatus']) => {
    if (status === 'Active') return 'badge-positive';
    if (status === 'Upcoming') return 'badge-warning';
    if (status === 'Missed') return 'badge-negative';
    return 'badge-neutral';
  };

  return (
    <div className="page-shell">
      <div className="page-header">
        <div>
          <h1 className="page-title">My Examinations</h1>
          <p className="muted-text">
            View assigned assessments, check local schedule windows, and launch active exams.
          </p>
        </div>
      </div>

      {error && <div className="alert alert-error">{error}</div>}
      {loading && <div className="card loading-card">Loading assigned examinations...</div>}

      {!loading && exams.length === 0 && (
        <div className="card stack-sm">
          <h2 className="card-title">No Assigned Examinations</h2>
          <p className="muted-text">You do not have any published examinations assigned yet.</p>
        </div>
      )}

      {!loading && exams.length > 0 && (
        <div className="student-exams-grid">
          {exams.map((exam) => (
            <article key={exam.examId} className="card student-exam-card stack-md">
              <div className="card-header-row">
                <span className="badge badge-neutral">{exam.subjectName}</span>
                <span className={`badge ${getStatusBadgeClass(exam.windowStatus)}`}>
                  {exam.windowStatus}
                </span>
              </div>

              <div className="stack-sm">
                <h2 className="card-title">{exam.title}</h2>
                {exam.description && <p className="muted-text">{exam.description}</p>}
              </div>

              <div className="exam-meta-grid">
                <div>
                  <span className="caption">Starts (Local)</span>
                  <div className="strong-cell">{new Date(exam.scheduledStartUtc).toLocaleString()}</div>
                </div>
                <div>
                  <span className="caption">Ends (Local)</span>
                  <div className="strong-cell">{new Date(exam.scheduledEndUtc).toLocaleString()}</div>
                </div>
                <div>
                  <span className="caption">Duration</span>
                  <div className="strong-cell">{exam.durationMinutes} minutes</div>
                </div>
                <div>
                  <span className="caption">Passing / Total</span>
                  <div className="strong-cell">
                    {exam.passingMarks} / {exam.totalMarks} marks
                  </div>
                </div>
              </div>

              <div className="badge-stack">
                <span className="badge badge-neutral">Proctoring: {exam.proctoringPolicy.strictnessLevel}</span>
                {exam.proctoringPolicy.fullscreenPolicy === 'HardLock' ? (
                  <span className="badge badge-warning">Hard-Lock Fullscreen</span>
                ) : (
                  exam.proctoringPolicy.fullscreenPolicy === 'WarnOnly' && (
                    <span className="badge badge-neutral">Fullscreen WarnOnly</span>
                  )
                )}
                {exam.proctoringPolicy.trackTabSwitch && (
                  <span className="badge badge-neutral">Tab Monitoring</span>
                )}
                {exam.proctoringPolicy.blockCopyPaste && (
                  <span className="badge badge-neutral">Copy/Paste Blocked</span>
                )}
                {exam.proctoringPolicy.enableCameraMonitoring && (
                  <span className="badge badge-warning">
                    {exam.proctoringPolicy.requireCameraToStart ? 'Camera Required' : 'Camera Summary Active'}
                  </span>
                )}
              </div>

              <div className="student-exam-footer">
                {exam.windowStatus === 'Active' ? (
                  <button
                    type="button"
                    className="btn btn-primary btn-block"
                    disabled={startingExamId === exam.examId}
                    onClick={() => void handleStartOrResume(exam)}
                  >
                    {startingExamId === exam.examId
                      ? 'Opening Exam...'
                      : exam.attemptStatus === 'InProgress'
                        ? 'Resume Exam'
                        : 'Start Exam'}
                  </button>
                ) : (
                  <div className="caption">
                    {exam.windowStatus === 'Completed' && `Completed (${exam.attemptStatus ?? 'Submitted'})`}
                    {exam.windowStatus === 'Upcoming' && 'Exam window has not opened yet'}
                    {exam.windowStatus === 'Missed' && 'Scheduled window closed'}
                  </div>
                )}
              </div>
            </article>
          ))}
        </div>
      )}
    </div>
  );
}
