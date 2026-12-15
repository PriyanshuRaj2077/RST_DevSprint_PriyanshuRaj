import { NavLink, useNavigate } from 'react-router-dom';
import { useAuth } from '../context/AuthContext';

export default function Navbar() {
  const { user, logout } = useAuth();
  const navigate = useNavigate();

  if (!user) return null;

  const handleLogout = () => {
    logout();
    navigate('/login', { replace: true });
  };

  return (
    <header className="top-nav">
      <div className="top-nav-inner">
        <div className="nav-left">
          <NavLink
            to={user.role === 'Student' ? '/student/exams' : '/dashboard'}
            className="brand-mark"
          >
            <span className="brand-dot" aria-hidden="true" />
            <span>ExamSphere</span>
          </NavLink>

          <nav className="nav-links" aria-label="Main Navigation">
            {(user.role === 'Admin' || user.role === 'Examiner') && (
              <>
                <NavLink to="/dashboard" className={({ isActive }) => `nav-link ${isActive ? 'active' : ''}`}>
                  Dashboard
                </NavLink>
                <NavLink to="/subjects-questions" className={({ isActive }) => `nav-link ${isActive ? 'active' : ''}`}>
                  Subjects &amp; Questions
                </NavLink>
                <NavLink to="/exams" className={({ isActive }) => `nav-link ${isActive ? 'active' : ''}`}>
                  Exams
                </NavLink>
                {user.role === 'Admin' && (
                  <NavLink to="/users" className={({ isActive }) => `nav-link ${isActive ? 'active' : ''}`}>
                    Users
                  </NavLink>
                )}
              </>
            )}

            {user.role === 'Student' && (
              <>
                <NavLink to="/student/exams" className={({ isActive }) => `nav-link ${isActive ? 'active' : ''}`}>
                  My Exams
                </NavLink>
                <NavLink to="/student/results" className={({ isActive }) => `nav-link ${isActive ? 'active' : ''}`}>
                  My Results
                </NavLink>
              </>
            )}
          </nav>
        </div>

        <div className="nav-right">
          <div className="nav-user">
            <span className="nav-user-name">{user.fullName}</span>
            <span className="badge badge-neutral">{user.role}</span>
          </div>
          <button type="button" className="btn btn-tertiary btn-sm" onClick={handleLogout}>
            Sign out
          </button>
        </div>
      </div>
    </header>
  );
}
