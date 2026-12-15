import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import apiClient, { extractErrorMessage } from '../api/client';
import { useAuth } from '../context/AuthContext';
import type { DashboardSummary } from '../types';

export default function DashboardPage() {
  const { user } = useAuth();
  const [summary, setSummary] = useState<DashboardSummary | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    let cancelled = false;
    setLoading(true);
    apiClient
      .get<DashboardSummary>('/api/dashboard/summary')
      .then((res) => {
        if (!cancelled) {
          setSummary(res.data);
          setError(null);
        }
      })
      .catch((err) => {
        if (!cancelled) setError(extractErrorMessage(err, 'Failed to load dashboard summary.'));
      })
      .finally(() => {
        if (!cancelled) setLoading(false);
      });

    return () => {
      cancelled = true;
    };
  }, []);

  return (
    <div className="page-shell">
      <div className="page-header">
        <div>
          <h1 className="page-title">
            {user?.role === 'Admin' ? 'Platform Overview' : 'Examiner Dashboard'}
          </h1>
          <p className="muted-text">
            Live examination activity, participation rates, and browser monitoring signals.
          </p>
        </div>
        <div className="header-actions">
          <Link to="/exams" className="btn btn-primary">
            Manage Exams
          </Link>
        </div>
      </div>

      {error && <div className="alert alert-error">{error}</div>}
      {loading && <div className="card loading-card">Loading live dashboard metrics...</div>}

      {!loading && summary && (
        <>
          <div className="metrics-grid">
            <div className="card metric-card">
              <span className="metric-label">Total Students</span>
              <strong className="metric-value">{summary.totalStudents}</strong>
            </div>

            {user?.role === 'Admin' && (
              <div className="card metric-card">
                <span className="metric-label">Active Examiners</span>
                <strong className="metric-value">{summary.totalExaminers}</strong>
              </div>
            )}

            <div className="card metric-card">
              <span className="metric-label">Total Exams</span>
              <strong className="metric-value">{summary.totalExams}</strong>
              <span className="caption">
                {summary.upcomingExams} upcoming · {summary.activeExams} active · {summary.completedExams} completed
              </span>
            </div>

            <div className="card metric-card card-pale">
              <span className="metric-label">Active Windows</span>
              <strong className="metric-value">{summary.activeExams}</strong>
              <span className="caption">Currently open for attempts</span>
            </div>
          </div>

          <div className="card stack-sm">
            <div className="card-header-row">
              <div>
                <h2 className="card-title">Browser Monitoring Signals</h2>
                <p className="caption">Best-effort client-side events recorded across scoped examinations.</p>
              </div>
            </div>
            <div className="signals-row">
              <div className="signal-pill">
                <span className="caption">Tab Switches</span>
                <strong>{summary.activitySummary.totalTabSwitches}</strong>
              </div>
              <div className="signal-pill">
                <span className="caption">Window Blurs</span>
                <strong>{summary.activitySummary.totalWindowBlurs}</strong>
              </div>
              <div className="signal-pill">
                <span className="caption">Fullscreen Exits</span>
                <strong>{summary.activitySummary.totalFullscreenExits}</strong>
              </div>
              <div className="signal-pill">
                <span className="caption">Copy / Paste</span>
                <strong>{summary.activitySummary.totalCopyPastes}</strong>
              </div>
              <div className="signal-pill">
                <span className="caption">Context Menu</span>
                <strong>{summary.activitySummary.totalContextMenus}</strong>
              </div>
              <div className="signal-pill">
                <span className="caption">Audio Alerts</span>
                <strong>{(summary.activitySummary as typeof summary.activitySummary & { audioNoiseCount?: number }).audioNoiseCount ?? 0}</strong>
              </div>
              <div className="signal-pill">
                <span className="caption">Camera Alerts</span>
                <strong>{summary.activitySummary.totalCameraAlerts}</strong>
              </div>
              <div className="signal-pill">
                <span className="caption">Camera Heartbeats</span>
                <strong>{summary.activitySummary.totalCameraSummaries}</strong>
              </div>
            </div>
          </div>

          <div className="card stack-sm">
            <div className="card-header-row">
              <h2 className="card-title">Exam Participation &amp; Outcomes</h2>
            </div>

            {summary.examParticipation.length === 0 ? (
              <p className="muted-text">No examinations scheduled yet.</p>
            ) : (
              <div className="table-wrap">
                <table className="data-table">
                  <thead>
                    <tr>
                      <th>Examination</th>
                      <th>Subject</th>
                      <th>Window (Local)</th>
                      <th>Status</th>
                      <th>Assigned / Attempted</th>
                      <th>Passed / Failed</th>
                      <th>Signals</th>
                      <th>Review</th>
                    </tr>
                  </thead>
                  <tbody>
                    {summary.examParticipation.map((row) => (
                      <tr key={row.examId}>
                        <td className="strong-cell">{row.title}</td>
                        <td>{row.subjectName}</td>
                        <td className="nowrap-cell">
                          <div>{new Date(row.scheduledStartUtc).toLocaleString()}</div>
                          <div className="caption">to {new Date(row.scheduledEndUtc).toLocaleString()}</div>
                        </td>
                        <td>
                          <span className={`badge ${row.isPublished ? 'badge-positive' : 'badge-neutral'}`}>
                            {row.isPublished ? 'Published' : 'Draft'}
                          </span>
                        </td>
                        <td>
                          {row.assignedCount} / {row.attemptedCount}
                        </td>
                        <td>
                          <span className="badge badge-positive">{row.passedCount} Pass</span>{' '}
                          <span className="badge badge-negative">{row.failedCount} Fail</span>
                        </td>
                        <td>{row.totalActivityEvents}</td>
                        <td>
                          <Link to={`/exams/${row.examId}/review`} className="btn btn-secondary btn-sm">
                            Review
                          </Link>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </div>
        </>
      )}
    </div>
  );
}
