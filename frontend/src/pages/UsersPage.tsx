import { useCallback, useEffect, useState, type FormEvent } from 'react';
import apiClient, { extractErrorMessage } from '../api/client';
import { useAuth } from '../context/AuthContext';
import type { CreateUserRequest, UpdateUserRequest, UserResponse, UserRole } from '../types';

export default function UsersPage() {
  const { user: currentUser } = useAuth();
  const [users, setUsers] = useState<UserResponse[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [feedback, setFeedback] = useState<string | null>(null);

  const [fullName, setFullName] = useState('');
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [role, setRole] = useState<UserRole>('Student');
  const [creating, setCreating] = useState(false);

  const [editingUser, setEditingUser] = useState<UserResponse | null>(null);
  const [editFullName, setEditFullName] = useState('');
  const [editRole, setEditRole] = useState<UserRole>('Student');
  const [editIsActive, setEditIsActive] = useState(true);
  const [editPassword, setEditPassword] = useState('');
  const [savingEdit, setSavingEdit] = useState(false);

  const loadUsers = useCallback(async () => {
    setLoading(true);
    try {
      const res = await apiClient.get<UserResponse[]>('/api/users');
      setUsers(res.data);
      setError(null);
    } catch (err) {
      setError(extractErrorMessage(err, 'Failed to load users.'));
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    void loadUsers();
  }, [loadUsers]);

  const handleCreate = async (e: FormEvent) => {
    e.preventDefault();
    setError(null);
    setFeedback(null);
    setCreating(true);

    try {
      const payload: CreateUserRequest = { fullName, email, password, role };
      await apiClient.post<UserResponse>('/api/users', payload);
      setFullName('');
      setEmail('');
      setPassword('');
      setRole('Student');
      setFeedback('User created successfully.');
      await loadUsers();
    } catch (err) {
      setError(extractErrorMessage(err, 'Failed to create user.'));
    } finally {
      setCreating(false);
    }
  };

  const openEditModal = (u: UserResponse) => {
    setEditingUser(u);
    setEditFullName(u.fullName);
    setEditRole(u.role);
    setEditIsActive(u.isActive);
    setEditPassword('');
    setError(null);
    setFeedback(null);
  };

  const handleSaveEdit = async (e: FormEvent) => {
    e.preventDefault();
    if (!editingUser) return;

    setSavingEdit(true);
    setError(null);
    setFeedback(null);

    try {
      const payload: UpdateUserRequest = {
        fullName: editFullName,
        role: editRole,
        isActive: editIsActive,
        ...(editPassword.trim() ? { password: editPassword } : {}),
      };
      await apiClient.put<UserResponse>(`/api/users/${editingUser.id}`, payload);
      setEditingUser(null);
      setFeedback('User updated successfully.');
      await loadUsers();
    } catch (err) {
      setError(extractErrorMessage(err, 'Failed to update user.'));
    } finally {
      setSavingEdit(false);
    }
  };

  const handleDeactivate = async (target: UserResponse) => {
    setError(null);
    setFeedback(null);
    try {
      await apiClient.patch<UserResponse>(`/api/users/${target.id}/deactivate`);
      setFeedback(`Deactivated ${target.email}.`);
      await loadUsers();
    } catch (err) {
      setError(extractErrorMessage(err, 'Failed to deactivate user.'));
    }
  };

  return (
    <div className="page-shell">
      <div className="page-header">
        <div>
          <h1 className="page-title">User Management</h1>
          <p className="muted-text">Create Admin, Examiner, and Student accounts and manage access.</p>
        </div>
      </div>

      {error && <div className="alert alert-error">{error}</div>}
      {feedback && <div className="alert alert-success">{feedback}</div>}

      <div className="card stack-sm">
        <h2 className="card-title">Create User</h2>
        <form onSubmit={handleCreate} className="form-grid-4">
          <div className="form-field">
            <label htmlFor="create-fullname">Full Name</label>
            <input
              id="create-fullname"
              type="text"
              className="text-input"
              placeholder="e.g. Riya Nair"
              value={fullName}
              onChange={(e) => setFullName(e.target.value)}
              required
            />
          </div>
          <div className="form-field">
            <label htmlFor="create-email">Email</label>
            <input
              id="create-email"
              type="email"
              className="text-input"
              placeholder="riya@examsphere.dev"
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              required
            />
          </div>
          <div className="form-field">
            <label htmlFor="create-password">Password (min 6 chars)</label>
            <input
              id="create-password"
              type="password"
              className="text-input"
              placeholder="Minimum 6 characters"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              minLength={6}
              required
            />
          </div>
          <div className="form-field">
            <label htmlFor="create-role">Role</label>
            <select
              id="create-role"
              className="text-input"
              value={role}
              onChange={(e) => setRole(e.target.value as UserRole)}
            >
              <option value="Student">Student</option>
              <option value="Examiner">Examiner</option>
              <option value="Admin">Admin</option>
            </select>
          </div>
          <div className="form-actions-span">
            <button type="submit" className="btn btn-primary" disabled={creating}>
              {creating ? 'Creating...' : 'Create User'}
            </button>
          </div>
        </form>
      </div>

      <div className="card stack-sm">
        <h2 className="card-title">All Accounts ({users.length})</h2>
        {loading ? (
          <p className="muted-text">Loading users...</p>
        ) : (
          <div className="table-wrap">
            <table className="data-table">
              <thead>
                <tr>
                  <th>Full Name</th>
                  <th>Email</th>
                  <th>Role</th>
                  <th>Status</th>
                  <th>Created</th>
                  <th>Actions</th>
                </tr>
              </thead>
              <tbody>
                {users.map((u) => (
                  <tr key={u.id}>
                    <td className="strong-cell">{u.fullName}</td>
                    <td>{u.email}</td>
                    <td>
                      <span className="badge badge-neutral">{u.role}</span>
                    </td>
                    <td>
                      <span className={`badge ${u.isActive ? 'badge-positive' : 'badge-negative'}`}>
                        {u.isActive ? 'Active' : 'Inactive'}
                      </span>
                    </td>
                    <td className="nowrap-cell">{new Date(u.createdAt).toLocaleDateString()}</td>
                    <td className="actions-cell">
                      <button type="button" className="btn btn-secondary btn-sm" onClick={() => openEditModal(u)}>
                        Edit
                      </button>
                      {u.isActive && u.id !== currentUser?.id && (
                        <button
                          type="button"
                          className="btn btn-tertiary btn-sm"
                          onClick={() => void handleDeactivate(u)}
                        >
                          Deactivate
                        </button>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </div>

      {editingUser && (
        <div className="modal-backdrop" role="dialog" aria-modal="true" aria-labelledby="edit-user-title">
          <div className="card modal-card stack-sm">
            <div className="card-header-row">
              <h2 id="edit-user-title" className="card-title">Edit {editingUser.email}</h2>
              <button type="button" className="btn btn-tertiary btn-sm" onClick={() => setEditingUser(null)}>
                Close
              </button>
            </div>
            <form onSubmit={handleSaveEdit} className="stack-md">
              <div className="form-field">
                <label htmlFor="edit-fullname">Full Name</label>
                <input
                  id="edit-fullname"
                  type="text"
                  className="text-input"
                  value={editFullName}
                  onChange={(e) => setEditFullName(e.target.value)}
                  required
                />
              </div>
              <div className="form-grid-2">
                <div className="form-field">
                  <label htmlFor="edit-role">Role</label>
                  <select
                    id="edit-role"
                    className="text-input"
                    value={editRole}
                    onChange={(e) => setEditRole(e.target.value as UserRole)}
                  >
                    <option value="Student">Student</option>
                    <option value="Examiner">Examiner</option>
                    <option value="Admin">Admin</option>
                  </select>
                </div>
                <div className="form-field">
                  <label htmlFor="edit-active">Account Status</label>
                  <select
                    id="edit-active"
                    className="text-input"
                    value={editIsActive ? 'true' : 'false'}
                    onChange={(e) => setEditIsActive(e.target.value === 'true')}
                  >
                    <option value="true">Active</option>
                    <option value="false">Inactive</option>
                  </select>
                </div>
              </div>
              <div className="form-field">
                <label htmlFor="edit-password">Reset Password (optional)</label>
                <input
                  id="edit-password"
                  type="password"
                  className="text-input"
                  placeholder="Leave blank to keep existing password"
                  value={editPassword}
                  onChange={(e) => setEditPassword(e.target.value)}
                />
              </div>
              <div className="modal-actions">
                <button type="button" className="btn btn-secondary" onClick={() => setEditingUser(null)}>
                  Cancel
                </button>
                <button type="submit" className="btn btn-primary" disabled={savingEdit}>
                  {savingEdit ? 'Saving...' : 'Save Changes'}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}
    </div>
  );
}
