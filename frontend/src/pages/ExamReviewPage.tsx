import { useEffect, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import apiClient, { extractErrorMessage } from '../api/client';
import type { ExamMonitoringReport, ExamResultsReport, StudentExamMonitoringDetail } from '../types';

type SourceFilter = 'All' | 'Browser' | 'Camera';

export default function ExamReviewPage() {
  const { examId } = useParams<{ examId: string }>();
  const [resultsReport, setResultsReport] = useState<ExamResultsReport | null>(null);
  const [monitoringReport, setMonitoringReport] = useState<ExamMonitoringReport | null>(null);
  const [studentDetail, setStudentDetail] = useState<StudentExamMonitoringDetail | null>(null);
  const [sourceFilter, setSourceFilter] = useState<SourceFilter>('All');
  const [loadingDetail, setLoadingDetail] = useState(false);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const openStudentTimeline = async (studentId: string) => {
    if (!examId) return;
    setLoadingDetail(true);
    setSourceFilter('All');
    setError(null);
    try {
      const res = await apiClient.get<StudentExamMonitoringDetail>(
        `/api/monitoring/exam/${examId}/student/${studentId}`,
      );
      setStudentDetail(res.data);
    } catch (err) {
      setError(extractErrorMessage(err, 'Failed to load student activity timeline.'));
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

  const filteredStudentLogs = studentDetail
    ? studentDetail.logs.filter((log) => (sourceFilter === 'All' ? true : log.source === sourceFilter))
    : [];

  return (
    <div className="page-shell">
      <div className="page-header">
        <div>
          <h1 className="page-title">
            {resultsReport ? `Review · ${resultsReport.summary.examTitle}` : 'Examination Review'}
          </h1>
          <p className="muted-text">Student scores, completion status, and browser/camera activity logs.</p>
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
                          <button
                            type="button"
                            className="student-link-btn"
                            title="Click to view all activities for this student"
                            disabled={loadingDetail}
                            onClick={() => void openStudentTimeline(r.studentId)}
                          >
                            {r.studentName}
                          </button>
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

          {studentDetail && (
            <section className="card stack-md" aria-labelledby="student-inspector-title">
              <div className="card-header-row">
                <div>
                  <h2 id="student-inspector-title" className="card-title">
                    Student Activity Inspector · {studentDetail.student.studentName}
                  </h2>
                  <p className="caption">
                    {studentDetail.student.email} · Attempt Status:{' '}
                    {studentDetail.student.attemptStatus ?? 'Not Started'}
                    {studentDetail.student.startedAtUtc
                      ? ` · Started: ${new Date(studentDetail.student.startedAtUtc).toLocaleString()}`
                      : ''}
                    {studentDetail.student.submittedAtUtc
                      ? ` · Submitted: ${new Date(studentDetail.student.submittedAtUtc).toLocaleString()}`
                      : ''}
                  </p>
                </div>
                <button
                  type="button"
                  className="btn btn-secondary btn-sm"
                  onClick={() => {
                    setStudentDetail(null);
                    setSourceFilter('All');
                  }}
                >
                  ← Back to All Students
                </button>
              </div>

              <div className="inspector-metrics-group">
                <div className="stack-sm">
                  <span className="metric-label">Browser Signals</span>
                  <div className="signals-row">
                    <div className="signal-pill">
                      <span className="caption">Tab Switch</span>
                      <strong>{studentDetail.counts.tabSwitchCount}</strong>
                    </div>
                    <div className="signal-pill">
                      <span className="caption">Window Blur</span>
                      <strong>{studentDetail.counts.windowBlurCount}</strong>
                    </div>
                    <div className="signal-pill">
                      <span className="caption">Fullscreen Exit</span>
                      <strong>{studentDetail.counts.fullscreenExitCount}</strong>
                    </div>
                    <div className="signal-pill">
                      <span className="caption">Copy / Paste</span>
                      <strong>{studentDetail.counts.copyPasteCount}</strong>
                    </div>
                    <div className="signal-pill">
                      <span className="caption">Context Menu</span>
                      <strong>{studentDetail.counts.contextMenuCount}</strong>
                    </div>
                    <div className="signal-pill">
                      <span className="caption">Audio Alerts</span>
                      <strong>{(studentDetail.counts as typeof studentDetail.counts & { audioNoiseCount?: number }).audioNoiseCount ?? 0}</strong>
                    </div>
                  </div>
                </div>

                <div className="stack-sm">
                  <span className="metric-label">Camera Text-Detection Alerts</span>
                  <div className="signals-row">
                    <div className="signal-pill">
                      <span className="caption">No Face</span>
                      <strong>{studentDetail.counts.cameraNoFaceCount}</strong>
                    </div>
                    <div className="signal-pill">
                      <span className="caption">Multiple Faces</span>
                      <strong>{studentDetail.counts.cameraMultipleFacesCount}</strong>
                    </div>
                    <div className="signal-pill">
                      <span className="caption">Camera Obstructed</span>
                      <strong>{studentDetail.counts.cameraObstructedCount}</strong>
                    </div>
                    <div className="signal-pill">
                      <span className="caption">Camera Disconnected</span>
                      <strong>{studentDetail.counts.cameraDisconnectedCount}</strong>
                    </div>
                    <div className="signal-pill">
                      <span className="caption">Total Violations</span>
                      <strong>{studentDetail.counts.totalViolations}</strong>
                    </div>
                  </div>
                </div>
              </div>

              <div className="card-header-row">
                <span className="caption">
                  Showing {filteredStudentLogs.length} of {studentDetail.logs.length} events
                </span>
                <div className="filters-row" role="group" aria-label="Filter student logs by source">
                  {(
                    [
                      { value: 'All', label: 'All' },
                      { value: 'Browser', label: 'Browser Only' },
                      { value: 'Camera', label: 'Camera Only' },
                    ] as const
                  ).map((opt) => (
                    <button
                      key={opt.value}
                      type="button"
                      className={`btn btn-sm ${sourceFilter === opt.value ? 'btn-primary' : 'btn-secondary'}`}
                      onClick={() => setSourceFilter(opt.value)}
                    >
                      {opt.label}
                    </button>
                  ))}
                </div>
              </div>

              {filteredStudentLogs.length === 0 ? (
                <p className="muted-text">No monitoring events match the selected filter.</p>
              ) : (
                <div className="table-wrap">
                  <table className="data-table">
                    <thead>
                      <tr>
                        <th>Time (Local)</th>
                        <th>Source</th>
                        <th>Event</th>
                        <th>Violation</th>
                        <th>Detected Text Summary</th>
                      </tr>
                    </thead>
                    <tbody>
                      {filteredStudentLogs.map((log) => (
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
                          <td>
                            <span className={`badge ${log.isViolation ? 'badge-warning' : 'badge-neutral'}`}>
                              {log.isViolation ? 'Violation' : 'Summary'}
                            </span>
                          </td>
                          <td>{log.details || '—'}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}
            </section>
          )}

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
                      <th>Audio Alerts</th>
                      <th>Camera Alerts</th>
                      <th>Violations</th>
                      <th>Total Events</th>
                    </tr>
                  </thead>
                  <tbody>
                    {monitoringReport.studentSummaries.map((s) => (
                      <tr key={s.attemptId}>
                        <td>
                          <button
                            type="button"
                            className="student-link-btn"
                            title="Click to view all activities for this student"
                            disabled={loadingDetail}
                            onClick={() => void openStudentTimeline(s.studentId)}
                          >
                            {s.studentName}
                          </button>
                          <div className="caption">{s.email}</div>
                        </td>
                        <td>{s.tabSwitchCount}</td>
                        <td>{s.windowBlurCount}</td>
                        <td>{s.fullscreenExitCount}</td>
                        <td>{s.copyPasteCount}</td>
                        <td>{s.contextMenuCount}</td>
                        <td>{(s as typeof s & { audioNoiseCount?: number }).audioNoiseCount ?? 0}</td>
                        <td>{s.totalCameraAlerts}</td>
                        <td className="strong-cell">{s.totalViolations}</td>
                        <td>{s.totalEvents}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </div>

          <div className="card stack-sm">
            <h2 className="card-title">Chronological Activity Log ({monitoringReport.logs.length})</h2>
            {monitoringReport.logs.length === 0 ? (
              <p className="muted-text">No browser or camera monitoring events logged for this exam.</p>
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
                      <th>Summary / Details</th>
                    </tr>
                  </thead>
                  <tbody>
                    {monitoringReport.logs.map((log) => (
                      <tr key={log.id}>
                        <td className="nowrap-cell">{new Date(log.occurredAtUtc).toLocaleString()}</td>
                        <td>
                          <button
                            type="button"
                            className="student-link-btn"
                            title="Click to view all activities for this student"
                            disabled={loadingDetail}
                            onClick={() => void openStudentTimeline(log.studentId)}
                          >
                            {log.studentName}
                          </button>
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
    </div>
  );
}
