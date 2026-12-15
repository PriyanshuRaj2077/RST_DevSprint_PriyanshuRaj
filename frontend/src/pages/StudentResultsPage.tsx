import { useEffect, useState } from 'react';
import apiClient, { extractErrorMessage } from '../api/client';
import type { StudentMyResult, StudentResultDetail } from '../types';

type QuestionFilter = 'All' | 'Wrong' | 'Unanswered' | 'Correct';

export default function StudentResultsPage() {
  const [results, setResults] = useState<StudentMyResult[]>([]);
  const [selectedDetail, setSelectedDetail] = useState<StudentResultDetail | null>(null);
  const [questionFilter, setQuestionFilter] = useState<QuestionFilter>('All');
  const [loadingDetail, setLoadingDetail] = useState(false);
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

  const handleOpenBreakdown = async (examId: string) => {
    setLoadingDetail(true);
    setQuestionFilter('All');
    setError(null);
    try {
      const res = await apiClient.get<StudentResultDetail>(`/api/results/my/${examId}`);
      setSelectedDetail(res.data);
    } catch (err) {
      setError(extractErrorMessage(err, 'Unable to load question-by-question breakdown.'));
    } finally {
      setLoadingDetail(false);
    }
  };

  const filteredQuestions = selectedDetail
    ? selectedDetail.questions.filter((q) =>
        questionFilter === 'All' ? true : q.status === questionFilter,
      )
    : [];

  return (
    <div className="page-shell">
      <div className="page-header">
        <div>
          <h1 className="page-title">My Results</h1>
          <p className="muted-text">
            Published scores, outcomes, and question-by-question review where permitted by your examiner.
          </p>
        </div>
      </div>

      {error && <div className="alert alert-error">{error}</div>}
      {loading && <div className="card loading-card">Loading results...</div>}

      {!loading && (
        <div className="card stack-sm">
          {results.length === 0 ? (
            <p className="muted-text">
              No published results available yet. Completed exams appear here once your examiner publishes results.
            </p>
          ) : (
            <div className="table-wrap">
              <table className="data-table">
                <thead>
                  <tr>
                    <th>Exam</th>
                    <th>Subject</th>
                    <th>Score</th>
                    <th>Accuracy</th>
                    <th>Outcome</th>
                    <th>Status</th>
                    <th>Evaluated (Local)</th>
                    <th>Question Review</th>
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
                        <div className="caption">{r.percentage}%</div>
                      </td>
                      <td>
                        <div className="badge-stack">
                          <span className="badge badge-positive">{r.correctCount} right</span>
                          <span className="badge badge-negative">{r.wrongCount} wrong</span>
                          {r.unansweredCount > 0 && (
                            <span className="badge badge-neutral">{r.unansweredCount} skipped</span>
                          )}
                        </div>
                      </td>
                      <td>
                        <span className={`badge ${r.isPassed ? 'badge-positive' : 'badge-negative'}`}>
                          {r.isPassed ? 'Passed' : 'Failed'}
                        </span>
                      </td>
                      <td>
                        <span className="badge badge-neutral">{r.attemptStatus}</span>
                      </td>
                      <td className="nowrap-cell">{new Date(r.evaluatedAtUtc).toLocaleString()}</td>
                      <td>
                        {r.allowAnswerReview ? (
                          <button
                            type="button"
                            className="btn btn-primary btn-sm"
                            disabled={loadingDetail}
                            onClick={() => void handleOpenBreakdown(r.examId)}
                          >
                            {selectedDetail?.examId === r.examId ? 'Viewing' : 'View Wrong / Answers'}
                          </button>
                        ) : (
                          <span className="caption">Score only</span>
                        )}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </div>
      )}

      {selectedDetail && (
        <section className="card stack-md" aria-labelledby="result-breakdown-title">
          <div className="card-header-row">
            <div>
              <h2 id="result-breakdown-title" className="card-title">
                Question Breakdown · {selectedDetail.examTitle}
              </h2>
              <p className="caption">
                {selectedDetail.subjectName} · Score: {selectedDetail.obtainedMarks}/{selectedDetail.totalMarks} (
                {selectedDetail.percentage}%)
              </p>
            </div>
            <button
              type="button"
              className="btn btn-secondary btn-sm"
              onClick={() => setSelectedDetail(null)}
            >
              ← Close Breakdown
            </button>
          </div>

          <div className="signals-row">
            <div className="signal-pill">
              <span className="caption">Correct</span>
              <strong>{selectedDetail.correctCount}</strong>
            </div>
            <div className="signal-pill">
              <span className="caption">Wrong</span>
              <strong>{selectedDetail.wrongCount}</strong>
            </div>
            <div className="signal-pill">
              <span className="caption">Unanswered</span>
              <strong>{selectedDetail.unansweredCount}</strong>
            </div>
          </div>

          <div className="card-header-row">
            <span className="caption">
              Showing {filteredQuestions.length} of {selectedDetail.questions.length} questions
            </span>
            <div className="filters-row" role="group" aria-label="Filter breakdown questions">
              {(
                [
                  { value: 'All', label: `All (${selectedDetail.questions.length})` },
                  { value: 'Wrong', label: `Wrong Only (${selectedDetail.wrongCount})` },
                  { value: 'Unanswered', label: `Skipped (${selectedDetail.unansweredCount})` },
                  { value: 'Correct', label: `Correct (${selectedDetail.correctCount})` },
                ] as const
              ).map((tab) => (
                <button
                  key={tab.value}
                  type="button"
                  className={`btn btn-sm ${questionFilter === tab.value ? 'btn-primary' : 'btn-secondary'}`}
                  onClick={() => setQuestionFilter(tab.value)}
                >
                  {tab.label}
                </button>
              ))}
            </div>
          </div>

          {filteredQuestions.length === 0 ? (
            <p className="muted-text">No questions match this filter.</p>
          ) : (
            <div className="stack-md">
              {filteredQuestions.map((q) => {
                const statusBadge =
                  q.status === 'Correct'
                    ? 'badge-positive'
                    : q.status === 'Wrong'
                      ? 'badge-negative'
                      : 'badge-warning';

                return (
                  <article key={q.questionId} className="review-question-card stack-sm">
                    <div className="card-header-row">
                      <div className="question-meta">
                        <span className="badge badge-neutral">Question {q.orderIndex}</span>
                        <span className="badge badge-neutral">{q.difficulty}</span>
                        <span className={ `badge ${statusBadge}` }>{q.status}</span>
                      </div>
                      <span className="strong-cell">
                        {q.awardedMarks} / {q.marks} pts
                      </span>
                    </div>

                    <p className="strong-cell">{q.text}</p>

                    <div className="options-preview-grid">
                      {q.options.map((opt, idx) => {
                        const letter = String.fromCharCode(65 + idx);
                        const rowClass = opt.isCorrect
                          ? 'is-correct'
                          : opt.isSelected && !opt.isCorrect
                            ? 'is-wrong'
                            : '';

                        return (
                          <div key={opt.id} className={`option-preview review-option-row ${rowClass}`}>
                            <span>
                              <strong>{letter}.</strong> {opt.optionText}
                            </span>
                            <span className="badge-stack">
                              {opt.isSelected && (
                                <span className={`badge ${opt.isCorrect ? 'badge-positive' : 'badge-negative'}`}>
                                  Your Answer
                                </span>
                              )}
                              {opt.isCorrect && (
                                <span className="badge badge-positive">Correct Answer</span>
                              )}
                            </span>
                          </div>
                        );
                      })}
                    </div>

                    {q.explanation && (
                      <div className="review-explanation-box">
                        <strong>Explanation:</strong> {q.explanation}
                      </div>
                    )}
                  </article>
                );
              })}
            </div>
          )}
        </section>
      )}
    </div>
  );
}
