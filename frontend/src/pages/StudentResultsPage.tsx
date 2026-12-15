import { useEffect, useState } from 'react';
import apiClient, { extractErrorMessage } from '../api/client';
import type { StudentMyResult } from '../types';

export default function StudentResultsPage() {
  const [results, setResults] = useState<StudentMyResult[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    let cancelled = false;
    apiClient
      .get<StudentMyResult[]>('/api/results/my')
      .then((res) => {
        if (!cancelled) {
          setResults(res.data);
          setError(null);
        }
      })
      .catch((err) => {
        if (!cancelled) setError(extractErrorMessage(err, 'Failed to load published results.'));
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
          <h1 className="page-title">My Results</h1>
          <p className="muted-text">Published scores and evaluation outcomes for your completed exams.</p>
        </div>
      </div>

      {error && <div className="alert alert-error">{error}</div>}
      {loading && <div className="card loading-card">Loading results...</div>}

      {!loading && (
        <div className="card stack-sm">
          {results.length === 0 ? (
            <p className="muted-text">No published results available yet.</p>
          ) : (
            <div className="table-wrap">
              <table className="data-table">
                <thead>
                  <tr>
                    <th>Exam</th>
                    <th>Subject</th>
                    <th>Score</th>
                    <th>Percentage</th>
                    <th>Outcome</th>
                    <th>Status</th>
                    <th>Evaluated (Local)</th>
                  </tr>
                </thead>
                <tbody>
                  {results.map((r) => (
                    <tr key={r.examId}>
                      <td className="strong-cell">{r.examTitle}</td>
                      <td>{r.subjectName}</td>
                      <td>
                        {r.obtainedMarks} / {r.totalMarks}{' '}
                        <span className="caption">(Pass: {r.passingMarks})</span>
                      </td>
                      <td className="strong-cell">{r.percentage}%</td>
                      <td>
                        <span className={`badge ${r.isPassed ? 'badge-positive' : 'badge-negative'}`}>
                          {r.isPassed ? 'Passed' : 'Failed'}
                        </span>
                      </td>
                      <td>
                        <span className="badge badge-neutral">{r.attemptStatus}</span>
                      </td>
                      <td className="nowrap-cell">{new Date(r.evaluatedAtUtc).toLocaleString()}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </div>
      )}
    </div>
  );
}
