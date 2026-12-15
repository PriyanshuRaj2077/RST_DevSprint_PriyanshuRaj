import { useState, type FormEvent } from 'react';
import { Link, Navigate, useNavigate } from 'react-router-dom';
import { extractErrorMessage } from '../api/client';
import { getHomePathForRole } from '../components/ProtectedRoute';
import { useAuth } from '../context/AuthContext';

const DEMO_ACCOUNTS = [
  { label: 'Admin', email: 'admin@examsphere.dev', password: 'Admin@12345' },
  { label: 'Examiner', email: 'examiner@examsphere.dev', password: 'Examiner@12345' },
  { label: 'Student 1', email: 'student1@examsphere.dev', password: 'Student@12345' },
  { label: 'Student 2', email: 'student2@examsphere.dev', password: 'Student@12345' },
];

export default function LoginPage() {
  const { user, login } = useAuth();
  const navigate = useNavigate();

  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);

  if (user) {
    return <Navigate to={getHomePathForRole(user.role)} replace />;
  }

  const handleSubmit = async (e: FormEvent) => {
    e.preventDefault();
    setError(null);
    setSubmitting(true);

    try {
      const authenticated = await login(email, password);
      navigate(getHomePathForRole(authenticated.role), { replace: true });
    } catch (err) {
      setError(extractErrorMessage(err, 'Unable to sign in. Please check your credentials.'));
    } finally {
      setSubmitting(false);
    }
  };

  const fillDemo = (demoEmail: string, demoPassword: string) => {
    setEmail(demoEmail);
    setPassword(demoPassword);
    setError(null);
  };

  return (
    <div className="login-shell">
      <div className="login-grid">
        <section className="login-hero">
          <div className="brand-mark">
            <span className="brand-dot" aria-hidden="true" />
            <span>ExamSphere</span>
          </div>
          <h1 className="display-hero">
            ASSESSMENTS BUILT FOR PRECISION.
          </h1>
          <p className="hero-subtitle">
            Server-enforced UTC exam windows, instant MCQ grading, and transparent browser activity review across Admin, Examiner, and Student portals.
          </p>

          <div className="card card-sage demo-card">
            <div className="demo-card-header">
              <h2>Demo Accounts</h2>
              <span className="caption">One-click credential fill</span>
            </div>
            <div className="demo-accounts-grid">
              {DEMO_ACCOUNTS.map((acc) => (
                <button
                  key={acc.email}
                  type="button"
                  className="demo-account-btn"
                  onClick={() => fillDemo(acc.email, acc.password)}
                >
                  <span className="demo-role">{acc.label}</span>
                  <span className="demo-email">{acc.email}</span>
                </button>
              ))}
            </div>
          </div>
        </section>

        <section className="card login-card">
          <h2 className="section-title">Sign in to ExamSphere</h2>
          <p className="muted-text">Enter your institutional credentials to continue.</p>

          {error && (
            <div className="alert alert-error" role="alert">
              {error}
            </div>
          )}

          <form onSubmit={handleSubmit} className="stack-md">
            <div className="form-field">
              <label htmlFor="login-email">Email address</label>
              <input
                id="login-email"
                type="email"
                className="text-input"
                placeholder="you@examsphere.dev"
                value={email}
                onChange={(e) => setEmail(e.target.value)}
                required
                autoComplete="email"
              />
            </div>

            <div className="form-field">
              <label htmlFor="login-password">Password</label>
              <input
                id="login-password"
                type="password"
                className="text-input"
                placeholder="Enter your password"
                value={password}
                onChange={(e) => setPassword(e.target.value)}
                required
                autoComplete="current-password"
              />
            </div>

            <button type="submit" className="btn btn-primary btn-block" disabled={submitting}>
              {submitting ? 'Signing in...' : 'Sign in'}
            </button>
          </form>

          <p className="auth-switch-row">
            New student?{' '}
            <Link to="/register" className="auth-switch-link">
              Create an account
            </Link>
          </p>
        </section>
      </div>
    </div>
  );
}
