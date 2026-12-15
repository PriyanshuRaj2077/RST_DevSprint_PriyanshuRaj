import { useCallback, useEffect, useState, type FormEvent } from 'react';
import apiClient, { extractErrorMessage } from '../api/client';
import type {
  DifficultyLevel,
  QuestionAdmin,
  QuestionOptionInput,
  SubjectResponse,
  UpsertQuestionRequest,
} from '../types';

const EMPTY_OPTIONS: QuestionOptionInput[] = [
  { optionText: '', isCorrect: true },
  { optionText: '', isCorrect: false },
  { optionText: '', isCorrect: false },
  { optionText: '', isCorrect: false },
];

export default function SubjectsQuestionsPage() {
  const [subjects, setSubjects] = useState<SubjectResponse[]>([]);
  const [questions, setQuestions] = useState<QuestionAdmin[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [feedback, setFeedback] = useState<string | null>(null);

  const [subjectName, setSubjectName] = useState('');
  const [subjectDescription, setSubjectDescription] = useState('');
  const [creatingSubject, setCreatingSubject] = useState(false);

  const [filterSubjectId, setFilterSubjectId] = useState('');
  const [filterDifficulty, setFilterDifficulty] = useState('');

  const [editingQuestionId, setEditingQuestionId] = useState<string | null>(null);
  const [qSubjectId, setQSubjectId] = useState('');
  const [qText, setQText] = useState('');
  const [qDifficulty, setQDifficulty] = useState<DifficultyLevel>('Medium');
  const [qMarks, setQMarks] = useState(2);
  const [qExplanation, setQExplanation] = useState('');
  const [qOptions, setQOptions] = useState<QuestionOptionInput[]>(() => EMPTY_OPTIONS.map((o) => ({ ...o })));
  const [savingQuestion, setSavingQuestion] = useState(false);

  const loadSubjects = useCallback(async () => {
    const res = await apiClient.get<SubjectResponse[]>('/api/subjects');
    setSubjects(res.data);
    setQSubjectId((prev) => prev || res.data[0]?.id || '');
  }, []);

  const loadQuestions = useCallback(async () => {
    const params: Record<string, string> = {};
    if (filterSubjectId) params.subjectId = filterSubjectId;
    if (filterDifficulty) params.difficulty = filterDifficulty;
    const res = await apiClient.get<QuestionAdmin[]>('/api/questions', { params });
    setQuestions(res.data);
  }, [filterSubjectId, filterDifficulty]);

  const loadAll = useCallback(async () => {
    setLoading(true);
    try {
      await Promise.all([loadSubjects(), loadQuestions()]);
      setError(null);
    } catch (err) {
      setError(extractErrorMessage(err, 'Failed to load subjects and questions.'));
    } finally {
      setLoading(false);
    }
  }, [loadSubjects, loadQuestions]);

  useEffect(() => {
    void loadAll();
  }, [loadAll]);

  const handleCreateSubject = async (e: FormEvent) => {
    e.preventDefault();
    setError(null);
    setFeedback(null);
    setCreatingSubject(true);

    try {
      await apiClient.post('/api/subjects', {
        name: subjectName,
        description: subjectDescription || undefined,
      });
      setSubjectName('');
      setSubjectDescription('');
      setFeedback('Subject created.');
      await loadSubjects();
    } catch (err) {
      setError(extractErrorMessage(err, 'Failed to create subject.'));
    } finally {
      setCreatingSubject(false);
    }
  };

  const handleDeleteSubject = async (id: string) => {
    setError(null);
    setFeedback(null);
    try {
      await apiClient.delete(`/api/subjects/${id}`);
      setFeedback('Subject deleted.');
      await loadSubjects();
    } catch (err) {
      setError(extractErrorMessage(err, 'Failed to delete subject.'));
    }
  };

  const resetQuestionForm = () => {
    setEditingQuestionId(null);
    setQText('');
    setQDifficulty('Medium');
    setQMarks(2);
    setQExplanation('');
    setQOptions(EMPTY_OPTIONS.map((o) => ({ ...o })));
  };

  const startEditQuestion = (q: QuestionAdmin) => {
    setEditingQuestionId(q.id);
    setQSubjectId(q.subjectId);
    setQText(q.text);
    setQDifficulty(q.difficulty);
    setQMarks(q.marks);
    setQExplanation(q.explanation || '');
    const mapped = q.options
      .slice()
      .sort((a, b) => a.orderIndex - b.orderIndex)
      .map((o) => ({ optionText: o.optionText, isCorrect: o.isCorrect }));
    while (mapped.length < 4) {
      mapped.push({ optionText: '', isCorrect: false });
    }
    setQOptions(mapped.slice(0, 4));
    setError(null);
    setFeedback(null);
  };

  const updateOptionText = (index: number, optionText: string) => {
    setQOptions((prev) => prev.map((opt, i) => (i === index ? { ...opt, optionText } : opt)));
  };

  const selectCorrectOption = (index: number) => {
    setQOptions((prev) => prev.map((opt, i) => ({ ...opt, isCorrect: i === index })));
  };

  const handleSaveQuestion = async (e: FormEvent) => {
    e.preventDefault();
    setError(null);
    setFeedback(null);
    setSavingQuestion(true);

    try {
      const payload: UpsertQuestionRequest = {
        subjectId: qSubjectId,
        text: qText,
        difficulty: qDifficulty,
        marks: Number(qMarks),
        explanation: qExplanation.trim() ? qExplanation : undefined,
        options: qOptions,
      };

      if (editingQuestionId) {
        await apiClient.put(`/api/questions/${editingQuestionId}`, payload);
        setFeedback('Question updated.');
      } else {
        await apiClient.post('/api/questions', payload);
        setFeedback('Question added to question bank.');
      }

      resetQuestionForm();
      await Promise.all([loadSubjects(), loadQuestions()]);
    } catch (err) {
      setError(extractErrorMessage(err, 'Failed to save question.'));
    } finally {
      setSavingQuestion(false);
    }
  };

  const handleDeleteQuestion = async (id: string) => {
    setError(null);
    setFeedback(null);
    try {
      await apiClient.delete(`/api/questions/${id}`);
      if (editingQuestionId === id) resetQuestionForm();
      setFeedback('Question deleted.');
      await Promise.all([loadSubjects(), loadQuestions()]);
    } catch (err) {
      setError(extractErrorMessage(err, 'Failed to delete question.'));
    }
  };

  return (
    <div className="page-shell">
      <div className="page-header">
        <div>
          <h1 className="page-title">Subjects &amp; Question Bank</h1>
          <p className="muted-text">Organize academic subjects and author validated 4-option MCQs.</p>
        </div>
      </div>

      {error && <div className="alert alert-error">{error}</div>}
      {feedback && <div className="alert alert-success">{feedback}</div>}

      <div className="split-grid">
        <div className="card stack-sm">
          <h2 className="card-title">Create Subject</h2>
          <form onSubmit={handleCreateSubject} className="stack-md">
            <div className="form-field">
              <label htmlFor="subj-name">Subject Name</label>
              <input
                id="subj-name"
                type="text"
                className="text-input"
                placeholder="e.g. Operating Systems"
                value={subjectName}
                onChange={(e) => setSubjectName(e.target.value)}
                required
              />
            </div>
            <div className="form-field">
              <label htmlFor="subj-desc">Description (optional)</label>
              <input
                id="subj-desc"
                type="text"
                className="text-input"
                placeholder="Core topics covered"
                value={subjectDescription}
                onChange={(e) => setSubjectDescription(e.target.value)}
              />
            </div>
            <button type="submit" className="btn btn-primary" disabled={creatingSubject}>
              {creatingSubject ? 'Adding...' : 'Add Subject'}
            </button>
          </form>
        </div>

        <div className="card stack-sm">
          <h2 className="card-title">Subjects ({subjects.length})</h2>
          {loading ? (
            <p className="muted-text">Loading subjects...</p>
          ) : (
            <div className="table-wrap">
              <table className="data-table">
                <thead>
                  <tr>
                    <th>Name</th>
                    <th>Questions</th>
                    <th>Exams</th>
                    <th>Action</th>
                  </tr>
                </thead>
                <tbody>
                  {subjects.map((s) => (
                    <tr key={s.id}>
                      <td>
                        <div className="strong-cell">{s.name}</div>
                        {s.description && <div className="caption">{s.description}</div>}
                      </td>
                      <td>{s.questionCount}</td>
                      <td>{s.examCount}</td>
                      <td>
                        <button
                          type="button"
                          className="btn btn-tertiary btn-sm"
                          onClick={() => void handleDeleteSubject(s.id)}
                        >
                          Delete
                        </button>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </div>
      </div>

      <div className="card stack-md">
        <div className="card-header-row">
          <h2 className="card-title">
            {editingQuestionId ? 'Edit MCQ Question' : 'Create MCQ Question'}
          </h2>
          {editingQuestionId && (
            <button type="button" className="btn btn-secondary btn-sm" onClick={resetQuestionForm}>
              Cancel Edit
            </button>
          )}
        </div>

        <form onSubmit={handleSaveQuestion} className="stack-md">
          <div className="form-grid-3">
            <div className="form-field">
              <label htmlFor="q-subject">Subject</label>
              <select
                id="q-subject"
                className="text-input"
                value={qSubjectId}
                onChange={(e) => setQSubjectId(e.target.value)}
                required
              >
                {subjects.map((s) => (
                  <option key={s.id} value={s.id}>
                    {s.name}
                  </option>
                ))}
              </select>
            </div>

            <div className="form-field">
              <label htmlFor="q-difficulty">Difficulty</label>
              <select
                id="q-difficulty"
                className="text-input"
                value={qDifficulty}
                onChange={(e) => setQDifficulty(e.target.value as DifficultyLevel)}
              >
                <option value="Easy">Easy</option>
                <option value="Medium">Medium</option>
                <option value="Hard">Hard</option>
              </select>
            </div>

            <div className="form-field">
              <label htmlFor="q-marks">Marks</label>
              <input
                id="q-marks"
                type="number"
                min={1}
                className="text-input"
                value={qMarks}
                onChange={(e) => setQMarks(Number(e.target.value))}
                required
              />
            </div>
          </div>

          <div className="form-field">
            <label htmlFor="q-text">Question Prompt</label>
            <textarea
              id="q-text"
              rows={2}
              className="text-input"
              placeholder="Enter the MCQ prompt..."
              value={qText}
              onChange={(e) => setQText(e.target.value)}
              required
            />
          </div>

          <div className="form-field">
            <label>4 Options (select the single correct answer)</label>
            <div className="options-builder">
              {qOptions.map((opt, idx) => (
                <div key={idx} className={`option-builder-row ${opt.isCorrect ? 'is-correct' : ''}`}>
                  <label className="radio-label">
                    <input
                      type="radio"
                      name="correct-option"
                      checked={opt.isCorrect}
                      onChange={() => selectCorrectOption(idx)}
                    />
                    <span>Correct</span>
                  </label>
                  <input
                    type="text"
                    className="text-input"
                    placeholder={`Option ${idx + 1}`}
                    value={opt.optionText}
                    onChange={(e) => updateOptionText(idx, e.target.value)}
                    required
                  />
                </div>
              ))}
            </div>
          </div>

          <div className="form-field">
            <label htmlFor="q-explanation">Explanation (optional)</label>
            <input
              id="q-explanation"
              type="text"
              className="text-input"
              placeholder="Brief rationale for the correct option"
              value={qExplanation}
              onChange={(e) => setQExplanation(e.target.value)}
            />
          </div>

          <div>
            <button type="submit" className="btn btn-primary" disabled={savingQuestion || subjects.length === 0}>
              {savingQuestion ? 'Saving...' : editingQuestionId ? 'Update Question' : 'Add Question'}
            </button>
          </div>
        </form>
      </div>

      <div className="card stack-sm">
        <div className="card-header-row">
          <h2 className="card-title">Question Bank ({questions.length})</h2>
          <div className="filters-row">
            <select
              aria-label="Filter by Subject"
              className="text-input input-sm"
              value={filterSubjectId}
              onChange={(e) => setFilterSubjectId(e.target.value)}
            >
              <option value="">All Subjects</option>
              {subjects.map((s) => (
                <option key={s.id} value={s.id}>
                  {s.name}
                </option>
              ))}
            </select>
            <select
              aria-label="Filter by Difficulty"
              className="text-input input-sm"
              value={filterDifficulty}
              onChange={(e) => setFilterDifficulty(e.target.value)}
            >
              <option value="">All Difficulties</option>
              <option value="Easy">Easy</option>
              <option value="Medium">Medium</option>
              <option value="Hard">Hard</option>
            </select>
          </div>
        </div>

        {questions.length === 0 ? (
          <p className="muted-text">No questions match the selected filters.</p>
        ) : (
          <div className="stack-sm">
            {questions.map((q) => (
              <div key={q.id} className="question-bank-item">
                <div className="question-bank-head">
                  <div className="question-meta">
                    <span className="badge badge-neutral">{q.subjectName}</span>
                    <span className="badge badge-neutral">{q.difficulty}</span>
                    <span className="badge badge-positive">{q.marks} pts</span>
                  </div>
                  <div className="actions-cell">
                    <button type="button" className="btn btn-secondary btn-sm" onClick={() => startEditQuestion(q)}>
                      Edit
                    </button>
                    <button
                      type="button"
                      className="btn btn-tertiary btn-sm"
                      onClick={() => void handleDeleteQuestion(q.id)}
                    >
                      Delete
                    </button>
                  </div>
                </div>
                <p className="strong-cell">{q.text}</p>
                <div className="options-preview-grid">
                  {q.options.map((opt) => (
                    <div key={opt.id} className={`option-preview ${opt.isCorrect ? 'correct' : ''}`}>
                      <span>{opt.optionText}</span>
                      {opt.isCorrect && <span className="badge badge-positive">Correct</span>}
                    </div>
                  ))}
                </div>
              </div>
            ))}
          </div>
        )}
      </div>
    </div>
  );
}
