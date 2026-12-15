import { useState } from 'react';
import { NavLink, useNavigate } from 'react-router-dom';
import { useAuth } from '../context/AuthContext';

interface NavItem {
  to: string;
  label: string;
  icon: 'dashboard' | 'questions' | 'exams' | 'users' | 'results';
}

function NavIcon({ kind }: { kind: NavItem['icon'] }) {
  switch (kind) {
    case 'dashboard':
      return (
        <svg viewBox="0 0 24 24" width="18" height="18" fill="none" stroke="currentColor" strokeWidth="2" aria-hidden="true">
          <rect x="3" y="3" width="7" height="9" rx="2" />
          <rect x="14" y="3" width="7" height="5" rx="2" />
          <rect x="14" y="12" width="7" height="9" rx="2" />
          <rect x="3" y="16" width="7" height="5" rx="2" />
        </svg>
      );
    case 'questions':
      return (
        <svg viewBox="0 0 24 24" width="18" height="18" fill="none" stroke="currentColor" strokeWidth="2" aria-hidden="true">
          <path d="M4 19.5A2.5 2.5 0 0 1 6.5 17H20" />
          <path d="M6.5 2H20v20H6.5A2.5 2.5 0 0 1 4 19.5v-15A2.5 2.5 0 0 1 6.5 2z" />
        </svg>
      );
    case 'exams':
      return (
        <svg viewBox="0 0 24 24" width="18" height="18" fill="none" stroke="currentColor" strokeWidth="2" aria-hidden="true">
          <rect x="4" y="3" width="16" height="18" rx="2" />
          <path d="M8 8h8M8 12h8M8 16h5" />
        </svg>
      );
    case 'users':
      return (
        <svg viewBox="0 0 24 24" width="18" height="18" fill="none" stroke="currentColor" strokeWidth="2" aria-hidden="true">
          <path d="M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2" />
          <circle cx="9" cy="7" r="4" />
          <path d="M22 21v-2a4 4 0 0 0-3-3.87" />
          <path d="M16 3.13a4 4 0 0 1 0 7.75" />
        </svg>
      );
    case 'results':
      return (
        <svg viewBox="0 0 24 24" width="18" height="18" fill="none" stroke="currentColor" strokeWidth="2" aria-hidden="true">
          <path d="M3 3v18h18" />
          <path d="m7 14 4-4 4 3 5-6" />
        </svg>
      );
  }
}

export default function Navbar() {
  const { user, logout } = useAuth();
  const navigate = useNavigate();
  const [mobileOpen, setMobileOpen] = useState(false);

  if (!user) return null;

  const homePath = user.role === 'Student' ? '/student/exams' : '/dashboard';

  const navItems: NavItem[] =
    user.role === 'Student'
      ? [
          { to: '/student/exams', label: 'My Exams', icon: 'exams' },
          { to: '/student/results', label: 'My Results', icon: 'results' },
        ]
      : [
          { to: '/dashboard', label: 'Dashboard', icon: 'dashboard' },
          { to: '/subjects-questions', label: 'Subjects & Questions', icon: 'questions' },
          { to: '/exams', label: 'Exams', icon: 'exams' },
          ...(user.role === 'Admin' ? [{ to: '/users', label: 'Users', icon: 'users' as const }] : []),
        ];

  const initials = user.fullName
    .split(' ')
    .filter(Boolean)
    .slice(0, 2)
    .map((part) => part[0]?.toUpperCase() ?? '')
    .join('');

  const handleLogout = () => {
    setMobileOpen(false);
    logout();
    navigate('/login', { replace: true });
  };

  return (
    <>
      <header className="mobile-nav-bar">
        <NavLink to={homePath} className="brand-mark" onClick={() => setMobileOpen(false)}>
          <span className="brand-dot" aria-hidden="true" />
          <span>ExamSphere</span>
        </NavLink>
        <button
          type="button"
          className="btn-icon-circular"
          aria-label={mobileOpen ? 'Close navigation menu' : 'Open navigation menu'}
          aria-expanded={mobileOpen}
          onClick={() => setMobileOpen((prev) => !prev)}
        >
          {mobileOpen ? (
            <svg viewBox="0 0 24 24" width="20" height="20" fill="none" stroke="currentColor" strokeWidth="2.2" aria-hidden="true">
              <path d="M18 6 6 18M6 6l12 12" />
            </svg>
          ) : (
            <svg viewBox="0 0 24 24" width="20" height="20" fill="none" stroke="currentColor" strokeWidth="2.2" aria-hidden="true">
              <path d="M4 7h16M4 12h16M4 17h16" />
            </svg>
          )}
        </button>
      </header>

      {mobileOpen && (
        <div
          className="side-nav-backdrop"
          aria-hidden="true"
          onClick={() => setMobileOpen(false)}
        />
      )}

      <aside className={`side-nav ${mobileOpen ? 'open' : ''}`} aria-label="Primary Navigation">
        <div className="side-nav-top">
          <div className="side-brand-block">
            <NavLink to={homePath} className="brand-mark" onClick={() => setMobileOpen(false)}>
              <span className="brand-dot" aria-hidden="true" />
              <span>ExamSphere</span>
            </NavLink>
            <span className="caption side-portal-label">{user.role} Portal</span>
          </div>

          <div className="side-nav-group">
            <span className="side-nav-heading">Navigation</span>
            <nav className="side-nav-links" aria-label="Main Options">
              {navItems.map((item) => (
                <NavLink
                  key={item.to}
                  to={item.to}
                  onClick={() => setMobileOpen(false)}
                  className={({ isActive }) => `side-nav-link ${isActive ? 'active' : ''}`}
                >
                  <span className="side-nav-icon">
                    <NavIcon kind={item.icon} />
                  </span>
                  <span className="side-nav-label">{item.label}</span>
                </NavLink>
              ))}
            </nav>
          </div>
        </div>

        <div className="side-nav-footer">
          <div className="side-user-card">
            <div className="side-user-avatar" aria-hidden="true">
              {initials || 'ES'}
            </div>
            <div className="side-user-meta">
              <span className="side-user-name">{user.fullName}</span>
              <span className="badge badge-positive">{user.role}</span>
            </div>
          </div>

          <button type="button" className="btn btn-tertiary btn-sm btn-block" onClick={handleLogout}>
            Sign out
          </button>
        </div>
      </aside>
    </>
  );
}
