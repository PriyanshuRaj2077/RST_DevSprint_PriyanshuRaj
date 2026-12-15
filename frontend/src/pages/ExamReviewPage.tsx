import { useEffect, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import apiClient, { extractErrorMessage } from '../api/client';
import type { ExamMonitoringReport, ExamResultsReport, StudentExamMonitoringDetail } from '../types';

export default function ExamReviewPage() {
  const { examId } = useParams<{ examId: string }>();
  const [resultsReport, setResultsReport] = useState<ExamResultsReport | null>(null);
  const [monitoringReport, setMonitoringReport] = useState<ExamMonitoringReport | null>(null);
  const [studentDetail, setStudentDetail] = useState<StudentExamMonitoringDetail | null>(null);
  const [loadingDetail, setLoadingDetail] = useState(false);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const openStudentTimeline = async (studentId: string) => {
    if (!examId) return;
    setLoadingDetail(true);
    setError(null);
    try {
      const res = await apiClient.get<StudentExamMonitoringDetail>(
        `/api/monitoring/exam/${examId}/student/${studentId}`,
      );
      setStudentDetail(res.data);
    } catch (err) {
      setError(extractErrorMessage(err, 'Failed to load student monitoring timeline.'));
    } finally {
      setLoadingDetail(false);
    }
  };

  useEffect(() => {
    if (!examId) return;

    let cancelled = false;
    setLoading(true);

    Promise.all([
      apiClient.get<ExamResultsReport>(`/api/results/exam/${examId}`),
      apiClient.get<ExamMonitoringReport>(`/api/monitoring/exam/${examId}`),
    ])
      .then(([resReport, monReport]) => {
        if (cancelled) return;
        setResultsReport(resReport.data);
        setMonitoringReport(monReport.data);
        setError(null);
      })
      .catch((err) => {
        if (!cancelled) setError(extractErrorMessage(err, 'Failed to load examination review report.'));
      })
      .finally(() => {
        if (!cancelled) setLoading(false);
      });

    return () => {
      cancelled = true;
    };
  }, [examId]);

  return (
    <div className="page-shell">
      <div className="page-header">
        <div>
          <h1 className="page-title">
            {resultsReport ? `Review · ${resultsReport.summary.examTitle}` : 'Examination Review'}
          </h1>
          <p className="muted-text">Student scores, completion status, and browser activity logs.</p>
        </div>
        <div className="header-actions">
          <Link to="/exams" className="btn btn-secondary">
            Back to Exams
          </Link>
        </div>
      </div>

      {error && <div className="alert alert-error">{error}</div>}
      {loading && <div className="card loading-card">Loading results and activity logs...</div>}

      {!loading && resultsReport && monitoringReport && (
        <>
          <div className="metrics-grid">
            <div className="card metric-card">
              <span className="metric-label">Assigned / Attempted</span>
              <strong className="metric-value">
                {resultsReport.summary.totalAttempted} / {resultsReport.summary.totalAssigned}
              </strong>
            </div>
            <div className="card metric-card card-pale">
              <span className="metric-label">Passed</span>
              <strong className="metric-value">{resultsReport.summary.passedCount}</strong>
            </div>
            <div className="card metric-card">
              <span className="metric-label">Failed</span>
              <strong className="metric-value">{resultsReport.summary.failedCount}</strong>
            </div>
            <div className="card metric-card">
              <span className="metric-label">Average Score</span>
              <strong className="metric-value">{resultsReport.summary.averagePercentage}%</strong>
              <span className="caption">
                Results {resultsReport.summary.resultsPublished ? 'Published' : 'Hidden from students'}
              </span>
            </div>
          </div>

          <div className="card stack-sm">
            <h2 className="card-title">Student Results ({resultsReport.results.length})</h2>
            {resultsReport.results.length === 0 ? (
              <p className="muted-text">No evaluated attempts yet.</p>
            ) : (
              <div className="table-wrap">
                <table className="data-table">
                  <thead>
                    <tr>
                      <th>Student</th>
                      <th>Status</th>
                      <th>Marks</th>
                      <th>Percentage</th>
                      <th>Outcome</th>
                      <th>Submitted (Local)</th>
                    </tr>
                  </thead>
                  <tbody>
                    {resultsReport.results.map((r) => (
                      <tr key={r.attemptId}>
                        <td>
                          <div className="strong-cell">{r.studentName}</div>
                          <div className="caption">{r.email}</div>
                        </td>
                        <td>
                          <span className="badge badge-neutral">{r.attemptStatus}</span>
                        </td>
                        <td>
                          {r.obtainedMarks} / {r.totalMarks}
                        </td>
                        <td>{r.percentage}%</td>
                        <td>
                          <span className={`badge ${r.isPassed ? 'badge-positive' : 'badge-negative'}`}>
                            {r.isPassed ? 'Passed' : 'Failed'}
                          </span>
                        </td>
                        <td className="nowrap-cell">
                          {r.submittedAtUtc ? new Date(r.submittedAtUtc).toLocaleString() : '—'}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </div>

          <div className="alert alert-warning">
            <strong>Notice:</strong> {monitoringReport.disclaimer}
          </div>

          <div className="card stack-sm">
            <h2 className="card-title">Student Activity Summary</h2>
            {monitoringReport.studentSummaries.length === 0 ? (
              <p className="muted-text">No student attempts recorded yet.</p>
            ) : (
              <div className="table-wrap">
                <table className="data-table">
                  <thead>
                    <tr>
                      <th>Student</th>
                      <th>Tab Switch</th>
                      <th>Window Blur</th>
                      <th>Fullscreen Exit</th>
                      <th>Copy / Paste</th>
                      <th>Context Menu</th>
                      <th>Camera Alerts</th>
                      <th>Violations</th>
                      <th>Timeline</th>
                    </tr>
                  </thead>
                  <tbody>
                    {monitoringReport.studentSummaries.map((s) => {
                      const cameraAlerts =
                        s.cameraNoFaceCount +
                        s.cameraMultipleFacesCount +
                        s.cameraObstructedCount +
                        s.cameraDisconnectedCount;
                      return (
                        <tr key={s.attemptId}>
                          <td>
                            <div className="strong-cell">{s.studentName}</div>
                            <div className="caption">{s.email}</div>
                          </td>
                          <td>{s.tabSwitchCount}</td>
                          <td>{s.windowBlurCount}</td>
                          <td>{s.fullscreenExitCount}</td>
                          <td>{s.copyPasteCount}</td>
                          <td>{s.contextMenuCount}</td>
                          <td>
                            {cameraAlerts}{' '}
                            <span className="caption">({s.cameraSummaryCount} ok)</span>
                          </td>
                          <td className="strong-cell">{s.violationCount}</td>
                          <td>
                            <button
                              type="button"
                              className="btn btn-secondary btn-sm"
                              disabled={loadingDetail}
                              onClick={() => void openStudentTimeline(s.studentId)}
                            >
                              View Timeline
                            </button>
                          </td>
                        </tr>
                      );
                    })}
                  </tbody>
                </table>
              </div>
            )}
          </div>

          <div className="card stack-sm">
            <h2 className="card-title">Chronological Activity Log ({monitoringReport.logs.length})</h2>
            {monitoringReport.logs.length === 0 ? (
              <p className="muted-text">No browser monitoring events logged for this exam.</p>
            ) : (
              <div className="table-wrap">
                <table className="data-table">
                  <thead>
                    <tr>
                      <th>Time (Local)</th>
                      <th>Student</th>
                      <th>Source</th>
                      <th>Event</th>
                      <th>Type</th>
                      <th>Details</th>
                    </tr>
                  </thead>
                  <tbody>
                    {monitoringReport.logs.map((log) => (
                      <tr key={log.id}>
                        <td className="nowrap-cell">{new Date(log.occurredAtUtc).toLocaleString()}</td>
                        <td>
                          <div className="strong-cell">{log.studentName}</div>
                          <div className="caption">{log.email}</div>
                        </td>
                        <td>
                          <span className="badge badge-neutral">{log.source}</span>
                        </td>
                        <td>
                          <span className={`badge ${log.isViolation ? 'badge-warning' : 'badge-positive'}`}>
                            {log.eventType}
                          </span>
                        </td>
                        <td>{log.isViolation ? 'Violation' : 'Summary'}</td>
                        <td>{log.details || '—'}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </div>
        </>
      )}

      {studentDetail && (
        <div className="modal-backdrop" role="dialog" aria-modal="true" aria-labelledby="student-timeline-title">
          <div className="card modal-card modal-wide stack-md">
            <div className="card-header-row">
              <div>
                <h2 id="student-timeline-title" className="card-title">
                  {studentDetail.summary.studentName} · Monitoring Timeline
                </h2>
                <p className="caption">
                  {studentDetail.summary.email} · Attempt Status: {studentDetail.attemptStatus} · Violations:{' '}
                  {studentDetail.summary.violationCount}
                </p>
              </div>
              <button type="button" className="btn btn-tertiary btn-sm" onClick={() => setStudentDetail(null)}>
                Close
              </button>
            </div>

            {studentDetail.logs.length === 0 ? (
              <p className="muted-text">No monitoring logs recorded for this student.</p>
            ) : (
              <div className="table-wrap modal-scroll-body">
                <table className="data-table">
                  <thead>
                    <tr>
                      <th>Time (Local)</th>
                      <th>Source</th>
                      <th>Event</th>
                      <th>Details</th>
                    </tr>
                  </thead>
                  <tbody>
                    {studentDetail.logs.map((log) => (
                      <tr key={log.id}>
                        <td className="nowrap-cell">{new Date(log.occurredAtUtc).toLocaleString()}</td>
                        <td>
                          <span className="badge badge-neutral">{log.source}</span>
                        </td>
                        <td>
                          <span className={`badge ${log.isViolation ? 'badge-warning' : 'badge-positive'}`}>
                            {log.eventType}
                          </span>
                        </td>
                        <td>{log.details || '—'}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </div>
        </div>
      )}
    </div>
  );
}
