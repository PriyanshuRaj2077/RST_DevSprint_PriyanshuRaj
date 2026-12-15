import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { Link } from 'react-router-dom';
import apiClient, { extractErrorMessage } from '../api/client';
import type {
  AssignStudentsResponse,
  ExamDetail,
  ExamSummary,
  FullscreenPolicy,
  ProctoringPolicyDto,
  ProctoringStrictnessLevel,
  QuestionAdmin,
  StudentLookup,
  SubjectResponse,
  UpsertExamRequest,
} from '../types';

const PROCTORING_PRESETS: Record<Exclude<ProctoringStrictnessLevel, 'Custom'>, ProctoringPolicyDto> = {
  Relaxed: {
    strictnessLevel: 'Relaxed',
    enableCameraMonitoring: false,
    requireCameraToStart: false,
    fullscreenPolicy: 'Off',
    trackTabSwitch: false,
    blockCopyPaste: false,
    maxViolationsBeforeAutoSubmit: null,
  },
  Standard: {
    strictnessLevel: 'Standard',
    enableCameraMonitoring: false,
    requireCameraToStart: false,
    fullscreenPolicy: 'WarnOnly',
    trackTabSwitch: true,
    blockCopyPaste: true,
    maxViolationsBeforeAutoSubmit: null,
  },
  Hardest: {
    strictnessLevel: 'Hardest',
    enableCameraMonitoring: true,
    requireCameraToStart: true,
    fullscreenPolicy: 'HardLock',
    trackTabSwitch: true,
    blockCopyPaste: true,
    maxViolationsBeforeAutoSubmit: 3,
  },
};

const PRESET_LEVELS: Array<{ value: ProctoringStrictnessLevel; label: string }> = [
  { value: 'Relaxed', label: 'Relaxed' },
  { value: 'Standard', label: 'Standard' },
  { value: 'Hardest', label: 'Hardest (Strict)' },
  { value: 'Custom', label: 'Custom' },
];

interface ProctoringPolicyEditorProps {
  idPrefix: string;
  value: ProctoringPolicyDto;
  onChange: (next: ProctoringPolicyDto) => void;
}

function ProctoringPolicyEditor({ idPrefix, value, onChange }: ProctoringPolicyEditorProps) {
  const selectPreset = (level: ProctoringStrictnessLevel) => {
    if (level === 'Custom') {
      onChange({ ...value, strictnessLevel: 'Custom' });
      return;
    }
    onChange({ ...PROCTORING_PRESETS[level] });
  };

  const updateCustom = (patch: Partial<ProctoringPolicyDto>) => {
    const merged: ProctoringPolicyDto = {
      ...value,
      ...patch,
      strictnessLevel: 'Custom',
    };
    if (!merged.enableCameraMonitoring) {
      merged.requireCameraToStart = false;
    }
    onChange(merged);
  };

  return (
    <div className="proctoring-panel">
      <div className="form-field">
        <label>Strictness Preset</label>
        <div className="preset-buttons-row" role="group" aria-label="Proctoring strictness preset">
          {PRESET_LEVELS.map((preset) => (
            <button
              key={preset.value}
              type="button"
              className={`btn btn-sm ${value.strictnessLevel === preset.value ? 'btn-primary' : 'btn-secondary'}`}
              onClick={() => selectPreset(preset.value)}
            >
              {preset.label}
            </button>
          ))}
        </div>
      </div>

      <div className="form-grid-2">
        <div className="form-field">
          <label htmlFor={`${idPrefix}-fs-policy`}>Fullscreen Mode</label>
          <select
            id={`${idPrefix}-fs-policy`}
            className="text-input"
            value={value.fullscreenPolicy}
            onChange={(e) => updateCustom({ fullscreenPolicy: e.target.value as FullscreenPolicy })}
          >
            <option value="Off">Off</option>
            <option value="WarnOnly">WarnOnly</option>
            <option value="HardLock">HardLock</option>
          </select>
        </div>

        <div className="form-field">
          <label htmlFor={`${idPrefix}-max-violations`}>Auto-Finalize After N Violations</label>
          <input
            id={`${idPrefix}-max-violations`}
            type="number"
            min={1}
            max={50}
            className="text-input"
            placeholder="Blank = disabled"
            value={value.maxViolationsBeforeAutoSubmit ?? ''}
            onChange={(e) =>
              updateCustom({
                maxViolationsBeforeAutoSubmit: e.target.value ? Number(e.target.value) : null,
              })
            }
          />
        </div>
      </div>

      <div className="proctoring-toggles-row">
        <label className="checkbox-inline">
          <input
            type="checkbox"
            checked={value.enableCameraMonitoring}
            onChange={(e) => updateCustom({ enableCameraMonitoring: e.target.checked })}
          />
          <span>Camera Monitoring (Text Summary Only)</span>
        </label>

        <label className="checkbox-inline">
          <input
            type="checkbox"
            disabled={!value.enableCameraMonitoring}
            checked={value.requireCameraToStart}
            onChange={(e) => updateCustom({ requireCameraToStart: e.target.checked })}
          />
          <span>Require Camera Active to Answer</span>
        </label>

        <label className="checkbox-inline">
          <input
            type="checkbox"
            checked={value.trackTabSwitch}
            onChange={(e) => updateCustom({ trackTabSwitch: e.target.checked })}
          />
          <span>Track Tab Switch &amp; Window Focus Loss</span>
        </label>

        <label className="checkbox-inline">
          <input
            type="checkbox"
            checked={value.blockCopyPaste}
            onChange={(e) => updateCustom({ blockCopyPaste: e.target.checked })}
          />
          <span>Block Copy, Paste &amp; Right-Click</span>
        </label>
      </div>
    </div>
  );
}

function toLocalDateTimeInput(date: Date): string {
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`;
}

export default function ExamsManagePage() {
  const [exams, setExams] = useState<ExamSummary[]>([]);
  const [subjects, setSubjects] = useState<SubjectResponse[]>([]);
  const [subjectQuestions, setSubjectQuestions] = useState<QuestionAdmin[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [feedback, setFeedback] = useState<string | null>(null);

  const [title, setTitle] = useState('');
  const [description, setDescription] = useState('');
  const [subjectId, setSubjectId] = useState('');
  const [selectedQuestionIds, setSelectedQuestionIds] = useState<string[]>([]);
  const [passingMarks, setPassingMarks] = useState(2);
  const [durationMinutes, setDurationMinutes] = useState<string>('30');
  const [startLocal, setStartLocal] = useState(() => toLocalDateTimeInput(new Date(Date.now() + 5 * 60_000)));
  const [endLocal, setEndLocal] = useState(() => toLocalDateTimeInput(new Date(Date.now() + 2 * 60 * 60_000)));
  const [autoPublishResults, setAutoPublishResults] = useState(false);
  const [allowAnswerReview, setAllowAnswerReview] = useState(true);
  const [creating, setCreating] = useState(false);

  const [assignExam, setAssignExam] = useState<ExamSummary | null>(null);
  const [allStudents, setAllStudents] = useState<StudentLookup[]>([]);
  const [selectedStudentIds, setSelectedStudentIds] = useState<string[]>([]);
  const [assigning, setAssigning] = useState(false);

  const [createProctoring, setCreateProctoring] = useState<ProctoringPolicyDto>(PROCTORING_PRESETS.Standard);
  const [proctoringExam, setProctoringExam] = useState<ExamSummary | null>(null);
  const [editProctoring, setEditProctoring] = useState<ProctoringPolicyDto>(PROCTORING_PRESETS.Standard);
  const [savingProctoring, setSavingProctoring] = useState(false);

  const loadInitialData = useCallback(async () => {
    setLoading(true);
    try {
      const [examsRes, subjectsRes] = await Promise.all([
        apiClient.get<ExamSummary[]>('/api/exams'),
        apiClient.get<SubjectResponse[]>('/api/subjects'),
      ]);
      setExams(examsRes.data);
      setSubjects(subjectsRes.data);
      setSubjectId((prev) => prev || subjectsRes.data[0]?.id || '');
      setError(null);
    } catch (err) {
      setError(extractErrorMessage(err, 'Failed to load examinations.'));
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    void loadInitialData();
  }, [loadInitialData]);

  useEffect(() => {
    if (!subjectId) {
      setSubjectQuestions([]);
      setSelectedQuestionIds([]);
      return;
    }

    let cancelled = false;
    apiClient
      .get<QuestionAdmin[]>('/api/questions', { params: { subjectId } })
      .then((res) => {
        if (!cancelled) {
          setSubjectQuestions(res.data);
          setSelectedQuestionIds([]);
        }
      })
      .catch((err) => {
        if (!cancelled) setError(extractErrorMessage(err, 'Failed to load questions for subject.'));
      });

    return () => {
      cancelled = true;
    };
  }, [subjectId]);

  const toggleQuestionId = (qId: string) => {
    setSelectedQuestionIds((prev) =>
      prev.includes(qId) ? prev.filter((id) => id !== qId) : [...prev, qId],
    );
  };

  const selectedTotalMarks = subjectQuestions
    .filter((q) => selectedQuestionIds.includes(q.id))
    .reduce((sum, q) => sum + q.marks, 0);

  const handleCreateExam = async (e: FormEvent) => {
    e.preventDefault();
    setError(null);
    setFeedback(null);
    setCreating(true);

    try {
      const payload: UpsertExamRequest = {
        title,
        description: description.trim() ? description : undefined,
        subjectId,
        scheduledStartUtc: new Date(startLocal).toISOString(),
        scheduledEndUtc: new Date(endLocal).toISOString(),
        durationMinutes: durationMinutes.trim() ? Number(durationMinutes) : null,
        passingMarks: Number(passingMarks),
        resultsPublished: autoPublishResults,
        allowAnswerReview,
        questionIds: selectedQuestionIds,
        proctoringPolicy: { ...createProctoring },
      };
      await apiClient.post<ExamDetail>('/api/exams', payload);
      setTitle('');
      setDescription('');
      setSelectedQuestionIds([]);
      setAutoPublishResults(false);
      setAllowAnswerReview(true);
      setCreateProctoring(PROCTORING_PRESETS.Standard);
      setFeedback('Examination scheduled successfully.');
      await loadInitialData();
    } catch (err) {
      setError(extractErrorMessage(err, 'Failed to create examination.'));
    } finally {
      setCreating(false);
    }
  };

  const handleTogglePublish = async (examId: string) => {
    setError(null);
    setFeedback(null);
    try {
      const res = await apiClient.patch<ExamSummary>(`/api/exams/${examId}/publish`);
      setExams((prev) => prev.map((e) => (e.id === examId ? res.data : e)));
      setFeedback(`Examination "${res.data.title}" is now ${res.data.isPublished ? 'published' : 'unpublished'}.`);
    } catch (err) {
      setError(extractErrorMessage(err, 'Failed to toggle publish status.'));
    }
  };

  const handleToggleResults = async (examId: string) => {
    setError(null);
    setFeedback(null);
    try {
      const res = await apiClient.patch<ExamSummary>(`/api/exams/${examId}/publish-results`);
      setExams((prev) => prev.map((e) => (e.id === examId ? res.data : e)));
      setFeedback(
        `Results for "${res.data.title}" are now ${res.data.resultsPublished ? 'published' : 'hidden'}.`,
      );
    } catch (err) {
      setError(extractErrorMessage(err, 'Failed to toggle results visibility.'));
    }
  };

  const handleToggleAnswerReview = async (examId: string) => {
    setError(null);
    setFeedback(null);
    try {
      const res = await apiClient.patch<ExamSummary>(`/api/exams/${examId}/answer-review`);
      setExams((prev) => prev.map((e) => (e.id === examId ? res.data : e)));
      setFeedback(
        `Question-by-question review for "${res.data.title}" is now ${res.data.allowAnswerReview ? 'enabled' : 'disabled'}.`,
      );
    } catch (err) {
      setError(extractErrorMessage(err, 'Failed to toggle answer review setting.'));
    }
  };

  const openAssignModal = async (exam: ExamSummary) => {
    setError(null);
    setFeedback(null);
    try {
      const [studentsRes, detailRes] = await Promise.all([
        apiClient.get<StudentLookup[]>('/api/exams/students'),
        apiClient.get<ExamDetail>(`/api/exams/${exam.id}`),
      ]);
      setAllStudents(studentsRes.data);
      setSelectedStudentIds(detailRes.data.assignedStudents.map((s) => s.id));
      setAssignExam(exam);
    } catch (err) {
      setError(extractErrorMessage(err, 'Failed to load student assignment list.'));
    }
  };

  const toggleStudentSelection = (studentId: string) => {
    setSelectedStudentIds((prev) =>
      prev.includes(studentId) ? prev.filter((id) => id !== studentId) : [...prev, studentId],
    );
  };

  const handleAssignSubmit = async (e: FormEvent) => {
    e.preventDefault();
    if (!assignExam) return;

    setAssigning(true);
    setError(null);
    setFeedback(null);

    try {
      const res = await apiClient.post<AssignStudentsResponse>(`/api/exams/${assignExam.id}/assign`, {
        studentIds: selectedStudentIds,
      });
      setAssignExam(null);
      setFeedback(
        `Assigned students updated (${res.data.newlyAssignedCount} new, ${res.data.totalAssignedCount} total).`,
      );
      await loadInitialData();
    } catch (err) {
      setError(extractErrorMessage(err, 'Failed to assign students.'));
    } finally {
      setAssigning(false);
    }
  };

  const openProctoringModal = (exam: ExamSummary) => {
    setError(null);
    setFeedback(null);
    setProctoringExam(exam);
    setEditProctoring({ ...exam.proctoringPolicy });
  };

  const handleSaveProctoring = async (e: FormEvent) => {
    e.preventDefault();
    if (!proctoringExam) return;

    setSavingProctoring(true);
    setError(null);
    setFeedback(null);

    try {
      const payload: ProctoringPolicyDto = {
        strictnessLevel: editProctoring.strictnessLevel,
        enableCameraMonitoring: editProctoring.enableCameraMonitoring,
        requireCameraToStart: editProctoring.enableCameraMonitoring
          ? editProctoring.requireCameraToStart
          : false,
        fullscreenPolicy: editProctoring.fullscreenPolicy,
        trackTabSwitch: editProctoring.trackTabSwitch,
        blockCopyPaste: editProctoring.blockCopyPaste,
        maxViolationsBeforeAutoSubmit: editProctoring.maxViolationsBeforeAutoSubmit,
      };
      const res = await apiClient.patch<ProctoringPolicyDto>(
        `/api/exams/${proctoringExam.id}/proctoring`,
        payload,
      );
      setExams((prev) =>
        prev.map((ex) => (ex.id === proctoringExam.id ? { ...ex, proctoringPolicy: res.data } : ex)),
      );
      setProctoringExam(null);
      setFeedback(`Updated proctoring settings for "${proctoringExam.title}".`);
    } catch (err) {
      setError(extractErrorMessage(err, 'Failed to update proctoring settings.'));
    } finally {
      setSavingProctoring(false);
    }
  };

  const statusBadgeClass = (status: ExamSummary['status']) => {
    if (status === 'Active') return 'badge-positive';
    if (status === 'Upcoming') return 'badge-warning';
    return 'badge-neutral';
  };

  return (
    <div className="page-shell">
      <div className="page-header">
        <div>
          <h1 className="page-title">Examination Scheduling</h1>
          <p className="muted-text">
            Schedule UTC windows, attach subject MCQs, publish exams, and assign students.
          </p>
        </div>
      </div>

      {error && <div className="alert alert-error">{error}</div>}
      {feedback && <div className="alert alert-success">{feedback}</div>}

      <div className="card stack-md">
        <h2 className="card-title">Schedule New Examination</h2>
        <form onSubmit={handleCreateExam} className="stack-md">
          <div className="form-grid-3">
            <div className="form-field">
              <label htmlFor="exam-title">Title</label>
              <input
                id="exam-title"
                type="text"
                className="text-input"
                placeholder="e.g. Midterm Assessment"
                value={title}
                onChange={(e) => setTitle(e.target.value)}
                required
              />
            </div>

            <div className="form-field">
              <label htmlFor="exam-subject">Subject</label>
              <select
                id="exam-subject"
                className="text-input"
                value={subjectId}
                onChange={(e) => setSubjectId(e.target.value)}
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
              <label htmlFor="exam-desc">Instructions / Description</label>
              <input
                id="exam-desc"
                type="text"
                className="text-input"
                placeholder="Optional instructions shown to students"
                value={description}
                onChange={(e) => setDescription(e.target.value)}
              />
            </div>
          </div>

          <div className="form-grid-4">
            <div className="form-field">
              <label htmlFor="exam-start">Start (Local Time)</label>
              <input
                id="exam-start"
                type="datetime-local"
                className="text-input"
                value={startLocal}
                onChange={(e) => setStartLocal(e.target.value)}
                required
              />
            </div>

            <div className="form-field">
              <label htmlFor="exam-end">End (Local Time)</label>
              <input
                id="exam-end"
                type="datetime-local"
                className="text-input"
                value={endLocal}
                onChange={(e) => setEndLocal(e.target.value)}
                required
              />
            </div>

            <div className="form-field">
              <label htmlFor="exam-duration">Duration (minutes, optional)</label>
              <input
                id="exam-duration"
                type="number"
                min={1}
                className="text-input"
                placeholder="Blank = full window"
                value={durationMinutes}
                onChange={(e) => setDurationMinutes(e.target.value)}
              />
            </div>

            <div className="form-field">
              <label htmlFor="exam-passing">Passing Marks (Max: {selectedTotalMarks})</label>
              <input
                id="exam-passing"
                type="number"
                min={0}
                className="text-input"
                value={passingMarks}
                onChange={(e) => setPassingMarks(Number(e.target.value))}
                required
              />
            </div>
          </div>

          <div className="form-field">
            <label>Results &amp; Student Answer Review</label>
            <div className="proctoring-panel">
              <div className="proctoring-toggles-row">
                <label className="checkbox-inline">
                  <input
                    type="checkbox"
                    checked={autoPublishResults}
                    onChange={(e) => setAutoPublishResults(e.target.checked)}
                  />
                  <span>Publish Results Automatically on Submission</span>
                </label>

                <label className="checkbox-inline">
                  <input
                    type="checkbox"
                    checked={allowAnswerReview}
                    onChange={(e) => setAllowAnswerReview(e.target.checked)}
                  />
                  <span>Allow Students to See Right/Wrong Questions &amp; Answers</span>
                </label>
              </div>
            </div>
          </div>

          <div className="form-field">
            <label>Proctoring &amp; Strictness Configuration</label>
            <ProctoringPolicyEditor
              idPrefix="create"
              value={createProctoring}
              onChange={setCreateProctoring}
            />
          </div>

          <div className="form-field">
            <label>
              Attach Subject Questions ({selectedQuestionIds.length} selected · Total Marks: {selectedTotalMarks})
            </label>
            {subjectQuestions.length === 0 ? (
              <p className="muted-text">No questions available for this subject yet.</p>
            ) : (
              <div className="checkbox-list">
                {subjectQuestions.map((q) => (
                  <label key={q.id} className="checkbox-row">
                    <input
                      type="checkbox"
                      checked={selectedQuestionIds.includes(q.id)}
                      onChange={() => toggleQuestionId(q.id)}
                    />
                    <span className="checkbox-text">{q.text}</span>
                    <span className="badge badge-neutral">{q.difficulty}</span>
                    <span className="badge badge-positive">{q.marks} pts</span>
                  </label>
                ))}
              </div>
            )}
          </div>

          <div>
            <button
              type="submit"
              className="btn btn-primary"
              disabled={creating || selectedQuestionIds.length === 0}
            >
              {creating ? 'Scheduling...' : 'Create Examination'}
            </button>
          </div>
        </form>
      </div>

      <div className="card stack-sm">
        <h2 className="card-title">Scheduled Examinations ({exams.length})</h2>
        {loading ? (
          <p className="muted-text">Loading examinations...</p>
        ) : exams.length === 0 ? (
          <p className="muted-text">No examinations created yet.</p>
        ) : (
          <div className="table-wrap">
            <table className="data-table">
              <thead>
                <tr>
                  <th>Title</th>
                  <th>Subject</th>
                  <th>Window (Local)</th>
                  <th>Duration / Marks</th>
                  <th>Status</th>
                  <th>Questions / Assigned</th>
                  <th>Controls</th>
                </tr>
              </thead>
              <tbody>
                {exams.map((exam) => (
                  <tr key={exam.id}>
                    <td className="strong-cell">{exam.title}</td>
                    <td>{exam.subjectName}</td>
                    <td className="nowrap-cell">
                      <div>{new Date(exam.scheduledStartUtc).toLocaleString()}</div>
                      <div className="caption">to {new Date(exam.scheduledEndUtc).toLocaleString()}</div>
                    </td>
                    <td>
                      {exam.durationMinutes} min · {exam.passingMarks}/{exam.totalMarks} pts
                    </td>
                    <td>
                      <div className="badge-stack">
                        <span className={`badge ${statusBadgeClass(exam.status)}`}>{exam.status}</span>
                        <span className={`badge ${exam.isPublished ? 'badge-positive' : 'badge-neutral'}`}>
                          {exam.isPublished ? 'Published' : 'Draft'}
                        </span>
                        <span className={`badge ${exam.resultsPublished ? 'badge-positive' : 'badge-neutral'}`}>
                          {exam.resultsPublished ? 'Results Live' : 'Results Hidden'}
                        </span>
                        <span className={`badge ${exam.allowAnswerReview ? 'badge-positive' : 'badge-neutral'}`}>
                          {exam.allowAnswerReview ? 'Answer Review ON' : 'Score Only'}
                        </span>
                        <span className="badge badge-neutral">
                          {exam.proctoringPolicy.strictnessLevel}
                        </span>
                        <span
                          className={`badge ${exam.proctoringPolicy.enableCameraMonitoring ? 'badge-warning' : 'badge-neutral'}`}
                        >
                          {exam.proctoringPolicy.enableCameraMonitoring ? 'Camera ON' : 'Camera OFF'}
                        </span>
                      </div>
                    </td>
                    <td>
                      {exam.questionCount} Qs · {exam.assignedStudentCount} Students
                    </td>
                    <td className="actions-cell">
                      <button
                        type="button"
                        className="btn btn-secondary btn-sm"
                        onClick={() => void handleTogglePublish(exam.id)}
                      >
                        {exam.isPublished ? 'Unpublish' : 'Publish'}
                      </button>
                      <button
                        type="button"
                        className="btn btn-secondary btn-sm"
                        onClick={() => void handleToggleResults(exam.id)}
                      >
                        {exam.resultsPublished ? 'Hide Results' : 'Publish Results'}
                      </button>
                      <button
                        type="button"
                        className="btn btn-tertiary btn-sm"
                        onClick={() => void handleToggleAnswerReview(exam.id)}
                      >
                        {exam.allowAnswerReview ? 'Disable Review' : 'Allow Review'}
                      </button>
                      <button
                        type="button"
                        className="btn btn-tertiary btn-sm"
                        onClick={() => openProctoringModal(exam)}
                      >
                        Proctoring
                      </button>
                      <button
                        type="button"
                        className="btn btn-tertiary btn-sm"
                        onClick={() => void openAssignModal(exam)}
                      >
                        Assign Students
                      </button>
                      <Link to={`/exams/${exam.id}/review`} className="btn btn-primary btn-sm">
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

      {proctoringExam && (
        <div className="modal-backdrop" role="dialog" aria-modal="true" aria-labelledby="proctoring-modal-title">
          <div className="card modal-card stack-sm">
            <div className="card-header-row">
              <h2 id="proctoring-modal-title" className="card-title">
                Proctoring · {proctoringExam.title}
              </h2>
              <button
                type="button"
                className="btn btn-tertiary btn-sm"
                onClick={() => setProctoringExam(null)}
              >
                Close
              </button>
            </div>
            <form onSubmit={handleSaveProctoring} className="stack-md">
              <ProctoringPolicyEditor
                idPrefix="edit"
                value={editProctoring}
                onChange={setEditProctoring}
              />

              <div className="modal-actions">
                <button type="button" className="btn btn-secondary" onClick={() => setProctoringExam(null)}>
                  Cancel
                </button>
                <button type="submit" className="btn btn-primary" disabled={savingProctoring}>
                  {savingProctoring ? 'Saving...' : 'Save Proctoring'}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}

      {assignExam && (
        <div className="modal-backdrop" role="dialog" aria-modal="true" aria-labelledby="assign-modal-title">
          <div className="card modal-card stack-sm">
            <div className="card-header-row">
              <h2 id="assign-modal-title" className="card-title">Assign Students · {assignExam.title}</h2>
              <button type="button" className="btn btn-tertiary btn-sm" onClick={() => setAssignExam(null)}>
                Close
              </button>
            </div>
            <form onSubmit={handleAssignSubmit} className="stack-md">
              {allStudents.length === 0 ? (
                <p className="muted-text">No active student accounts found.</p>
              ) : (
                <div className="checkbox-list">
                  {allStudents.map((s) => (
                    <label key={s.id} className="checkbox-row">
                      <input
                        type="checkbox"
                        checked={selectedStudentIds.includes(s.id)}
                        onChange={() => toggleStudentSelection(s.id)}
                      />
                      <span className="checkbox-text">
                        <strong>{s.fullName}</strong> <span className="caption">({s.email})</span>
                      </span>
                    </label>
                  ))}
                </div>
              )}
              <div className="modal-actions">
                <button type="button" className="btn btn-secondary" onClick={() => setAssignExam(null)}>
                  Cancel
                </button>
                <button
                  type="submit"
                  className="btn btn-primary"
                  disabled={assigning || selectedStudentIds.length === 0}
                >
                  {assigning ? 'Assigning...' : 'Save Assignments'}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}
    </div>
  );
}
