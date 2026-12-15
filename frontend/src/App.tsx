import { BrowserRouter, Navigate, Outlet, Route, Routes } from 'react-router-dom';
import Navbar from './components/Navbar';
import ProtectedRoute, { getHomePathForRole } from './components/ProtectedRoute';
import { AuthProvider, useAuth } from './context/AuthContext';
import DashboardPage from './pages/DashboardPage';
import ExamReviewPage from './pages/ExamReviewPage';
import ExamsManagePage from './pages/ExamsManagePage';
import LoginPage from './pages/LoginPage';
import RegisterPage from './pages/RegisterPage';
import StudentAttemptPage from './pages/StudentAttemptPage';
import StudentExamsPage from './pages/StudentExamsPage';
import StudentResultsPage from './pages/StudentResultsPage';
import SubjectsQuestionsPage from './pages/SubjectsQuestionsPage';
import UsersPage from './pages/UsersPage';

function AppLayout() {
  return (
    <div className="app-frame">
      <Navbar />
      <main className="main-content">
        <Outlet />
      </main>
    </div>
  );
}

function RootRedirect() {
  const { user, loading } = useAuth();
  if (loading) {
    return (
      <div className="page-shell">
        <div className="card loading-card">Loading ExamSphere...</div>
      </div>
    );
  }
  return <Navigate to={user ? getHomePathForRole(user.role) : '/login'} replace />;
}

export default function App() {
  return (
    <AuthProvider>
      <BrowserRouter>
        <Routes>
          <Route path="/login" element={<LoginPage />} />
          <Route path="/register" element={<RegisterPage />} />
          <Route path="/" element={<RootRedirect />} />

          <Route element={<AppLayout />}>
            <Route
              path="/dashboard"
              element={
                <ProtectedRoute allowedRoles={['Admin', 'Examiner']}>
                  <DashboardPage />
                </ProtectedRoute>
              }
            />
            <Route
              path="/users"
              element={
                <ProtectedRoute allowedRoles={['Admin']}>
                  <UsersPage />
                </ProtectedRoute>
              }
            />
            <Route
              path="/subjects-questions"
              element={
                <ProtectedRoute allowedRoles={['Admin', 'Examiner']}>
                  <SubjectsQuestionsPage />
                </ProtectedRoute>
              }
            />
            <Route
              path="/exams"
              element={
                <ProtectedRoute allowedRoles={['Admin', 'Examiner']}>
                  <ExamsManagePage />
                </ProtectedRoute>
              }
            />
            <Route
              path="/exams/:examId/review"
              element={
                <ProtectedRoute allowedRoles={['Admin', 'Examiner']}>
                  <ExamReviewPage />
                </ProtectedRoute>
              }
            />

            <Route
              path="/student/exams"
              element={
                <ProtectedRoute allowedRoles={['Student']}>
                  <StudentExamsPage />
                </ProtectedRoute>
              }
            />
            <Route
              path="/student/attempt/:attemptId"
              element={
                <ProtectedRoute allowedRoles={['Student']}>
                  <StudentAttemptPage />
                </ProtectedRoute>
              }
            />
            <Route
              path="/student/results"
              element={
                <ProtectedRoute allowedRoles={['Student']}>
                  <StudentResultsPage />
                </ProtectedRoute>
              }
            />
          </Route>

          <Route path="*" element={<Navigate to="/" replace />} />
        </Routes>
      </BrowserRouter>
    </AuthProvider>
  );
}
