export type UserRole = 'Admin' | 'Examiner' | 'Student';
export type DifficultyLevel = 'Easy' | 'Medium' | 'Hard';
export type AttemptStatus = 'InProgress' | 'Submitted' | 'TimedOut' | 'Evaluated';
export type ProctoringStrictnessLevel = 'Relaxed' | 'Standard' | 'Hardest' | 'Custom';
export type FullscreenPolicy = 'Off' | 'WarnOnly' | 'HardLock';

export interface ProctoringPolicyDto {
  strictnessLevel: ProctoringStrictnessLevel;
  enableCameraMonitoring: boolean;
  requireCameraToStart: boolean;
  fullscreenPolicy: FullscreenPolicy;
  trackTabSwitch: boolean;
  blockCopyPaste: boolean;
  maxViolationsBeforeAutoSubmit: number | null;
}

export interface AuthUser {
  id: string;
  fullName: string;
  email: string;
  role: UserRole;
}

export interface LoginResponse {
  token: string;
  expiresAtUtc: string;
  user: AuthUser;
}

export interface UserResponse {
  id: string;
  fullName: string;
  email: string;
  role: UserRole;
  isActive: boolean;
  createdAt: string;
  updatedAt: string | null;
}

export interface CreateUserRequest {
  fullName: string;
  email: string;
  password: string;
  role: UserRole;
}

export interface UpdateUserRequest {
  fullName: string;
  role: UserRole;
  isActive: boolean;
  password?: string;
}

export interface SubjectResponse {
  id: string;
  name: string;
  description: string | null;
  createdById: string;
  createdAt: string;
  questionCount: number;
  examCount: number;
}

export interface CreateSubjectRequest {
  name: string;
  description?: string;
}

export interface QuestionOptionInput {
  optionText: string;
  isCorrect: boolean;
}

export interface QuestionOptionAdmin {
  id: string;
  optionText: string;
  isCorrect: boolean;
  orderIndex: number;
}

export interface QuestionOptionStudent {
  id: string;
  optionText: string;
  orderIndex: number;
}

export interface QuestionAdmin {
  id: string;
  subjectId: string;
  subjectName: string;
  createdById: string;
  text: string;
  difficulty: DifficultyLevel;
  marks: number;
  explanation: string | null;
  createdAt: string;
  updatedAt: string | null;
  options: QuestionOptionAdmin[];
}

export interface QuestionStudent {
  id: string;
  subjectId: string;
  text: string;
  difficulty: DifficultyLevel;
  marks: number;
  orderIndex: number;
  options: QuestionOptionStudent[];
}

export interface UpsertQuestionRequest {
  subjectId: string;
  text: string;
  difficulty: DifficultyLevel;
  marks: number;
  explanation?: string;
  options: QuestionOptionInput[];
}

export interface ExamSummary {
  id: string;
  title: string;
  description: string | null;
  subjectId: string;
  subjectName: string;
  createdById: string;
  scheduledStartUtc: string;
  scheduledEndUtc: string;
  durationMinutes: number;
  totalMarks: number;
  passingMarks: number;
  isPublished: boolean;
  resultsPublished: boolean;
  allowAnswerReview: boolean;
  questionCount: number;
  assignedStudentCount: number;
  status: 'Upcoming' | 'Active' | 'Completed';
  proctoringPolicy: ProctoringPolicyDto;
  createdAt: string;
  updatedAt: string | null;
}

export interface AssignedStudent {
  id: string;
  fullName: string;
  email: string;
  assignedAt: string;
}

export interface ExamDetail extends ExamSummary {
  questions: QuestionAdmin[];
  assignedStudents: AssignedStudent[];
}

export interface UpsertExamRequest {
  title: string;
  description?: string;
  subjectId: string;
  scheduledStartUtc: string;
  scheduledEndUtc: string;
  durationMinutes: number | null;
  passingMarks: number;
  resultsPublished?: boolean;
  allowAnswerReview?: boolean;
  questionIds: string[];
  proctoringPolicy?: ProctoringPolicyDto;
}

export interface StudentLookup {
  id: string;
  fullName: string;
  email: string;
}

export interface AssignStudentsResponse {
  examId: string;
  newlyAssignedCount: number;
  totalAssignedCount: number;
}

export interface ExamResultsSummary {
  examId: string;
  examTitle: string;
  resultsPublished: boolean;
  allowAnswerReview: boolean;
  totalAssigned: number;
  totalAttempted: number;
  passedCount: number;
  failedCount: number;
  averagePercentage: number;
}

export interface ExamStudentResultRow {
  studentId: string;
  studentName: string;
  email: string;
  attemptId: string;
  attemptStatus: AttemptStatus;
  obtainedMarks: number;
  totalMarks: number;
  percentage: number;
  isPassed: boolean;
  submittedAtUtc: string | null;
}

export interface ExamResultsReport {
  summary: ExamResultsSummary;
  results: ExamStudentResultRow[];
}

export interface StudentMyResult {
  examId: string;
  attemptId: string;
  examTitle: string;
  subjectName: string;
  obtainedMarks: number;
  totalMarks: number;
  passingMarks: number;
  percentage: number;
  isPassed: boolean;
  correctCount: number;
  wrongCount: number;
  unansweredCount: number;
  allowAnswerReview: boolean;
  attemptStatus: AttemptStatus;
  evaluatedAtUtc: string;
}

export interface StudentQuestionReviewOption {
  id: string;
  optionText: string;
  orderIndex: number;
  isCorrect: boolean;
  isSelected: boolean;
}

export interface StudentQuestionReviewItem {
  questionId: string;
  orderIndex: number;
  text: string;
  difficulty: DifficultyLevel;
  marks: number;
  awardedMarks: number;
  status: 'Correct' | 'Wrong' | 'Unanswered';
  selectedOptionId: string | null;
  correctOptionId: string;
  explanation: string | null;
  options: StudentQuestionReviewOption[];
}

export interface StudentResultDetail {
  examId: string;
  attemptId: string;
  examTitle: string;
  subjectName: string;
  obtainedMarks: number;
  totalMarks: number;
  passingMarks: number;
  percentage: number;
  isPassed: boolean;
  correctCount: number;
  wrongCount: number;
  unansweredCount: number;
  attemptStatus: AttemptStatus;
  evaluatedAtUtc: string;
  questions: StudentQuestionReviewItem[];
}

export interface MonitoringEventResponse {
  id: string;
  eventType: string;
  source: 'Browser' | 'Camera';
  isViolation: boolean;
  violationCount: number;
  maxViolations: number | null;
  autoFinalized: boolean;
  message: string | null;
}

export interface StudentMonitoringSummary {
  studentId: string;
  studentName: string;
  email: string;
  attemptId: string;
  tabSwitchCount: number;
  windowBlurCount: number;
  fullscreenExitCount: number;
  copyPasteCount: number;
  contextMenuCount: number;
  cameraNoFaceCount: number;
  cameraMultipleFacesCount: number;
  cameraObstructedCount: number;
  cameraDisconnectedCount: number;
  totalCameraAlerts: number;
  totalViolations: number;
  totalEvents: number;
}

export interface MonitoringLogItem {
  id: string;
  attemptId: string;
  studentId: string;
  studentName: string;
  email: string;
  source: 'Browser' | 'Camera';
  eventType: string;
  isViolation: boolean;
  occurredAtUtc: string;
  details: string | null;
}

export interface ExamMonitoringReport {
  disclaimer: string;
  studentSummaries: StudentMonitoringSummary[];
  logs: MonitoringLogItem[];
}

export interface StudentExamMonitoringStudentInfo {
  studentId: string;
  studentName: string;
  email: string;
  attemptId: string | null;
  attemptStatus: AttemptStatus | null;
  startedAtUtc: string | null;
  submittedAtUtc: string | null;
}

export interface StudentExamMonitoringCounts {
  tabSwitchCount: number;
  windowBlurCount: number;
  fullscreenExitCount: number;
  copyPasteCount: number;
  contextMenuCount: number;
  cameraNoFaceCount: number;
  cameraMultipleFacesCount: number;
  cameraObstructedCount: number;
  cameraDisconnectedCount: number;
  cameraSummaryCount: number;
  totalViolations: number;
  totalEvents: number;
}

export interface StudentExamMonitoringDetail {
  disclaimer: string;
  student: StudentExamMonitoringStudentInfo;
  counts: StudentExamMonitoringCounts;
  logs: MonitoringLogItem[];
}

export interface ExamParticipation {
  examId: string;
  title: string;
  subjectName: string;
  scheduledStartUtc: string;
  scheduledEndUtc: string;
  isPublished: boolean;
  resultsPublished: boolean;
  assignedCount: number;
  attemptedCount: number;
  passedCount: number;
  failedCount: number;
  totalActivityEvents: number;
}

export interface DashboardActivitySummary {
  totalTabSwitches: number;
  totalWindowBlurs: number;
  totalFullscreenExits: number;
  totalCopyPastes: number;
  totalContextMenus: number;
  totalCameraAlerts: number;
  totalCameraSummaries: number;
}

export interface DashboardSummary {
  totalStudents: number;
  totalExaminers: number;
  totalExams: number;
  upcomingExams: number;
  activeExams: number;
  completedExams: number;
  examParticipation: ExamParticipation[];
  activitySummary: DashboardActivitySummary;
}

export interface StudentExamListItem {
  examId: string;
  title: string;
  description: string | null;
  subjectName: string;
  totalMarks: number;
  passingMarks: number;
  scheduledStartUtc: string;
  scheduledEndUtc: string;
  durationMinutes: number;
  serverUtcNow: string;
  attemptId: string | null;
  attemptStatus: AttemptStatus | null;
  windowStatus: 'Completed' | 'Active' | 'Upcoming' | 'Missed';
  proctoringPolicy: ProctoringPolicyDto;
}

export interface SavedAnswer {
  questionId: string;
  selectedOptionId: string | null;
}

export interface AttemptState {
  attemptId: string;
  examId: string;
  examTitle: string;
  instructions: string | null;
  status: AttemptStatus;
  startedAtUtc: string;
  effectiveDeadlineUtc: string;
  serverUtcNow: string;
  remainingSeconds: number;
  violationCount: number;
  proctoringPolicy: ProctoringPolicyDto;
  questions: QuestionStudent[];
  savedAnswers: SavedAnswer[];
}

export interface AttemptResultSummary {
  score: number;
  totalMarks: number;
  percentage: number;
  isPassed: boolean;
  correctCount: number;
  wrongCount: number;
  unansweredCount: number;
  evaluatedAtUtc: string;
}

export interface SubmitAttemptResponse {
  attemptId: string;
  status: AttemptStatus;
  submittedAtUtc: string;
  resultsPublished: boolean;
  result: AttemptResultSummary | null;
}
