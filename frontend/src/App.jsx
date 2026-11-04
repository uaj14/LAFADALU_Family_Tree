import { Navigate, Route, Routes } from 'react-router-dom'
import Layout from './components/Layout'
import RequireAuth from './components/RequireAuth'
import { LoginPage, RegisterPage } from './pages/AuthPages'
import TreesPage from './pages/TreesPage'
import TreeShell from './pages/TreeShell'
import TreeViewPage from './pages/TreeViewPage'
import MembersPage from './pages/MembersPage'
import MemberFormPage from './pages/MemberFormPage'
import MemberProfilePage from './pages/MemberProfilePage'
import InvitationsPage from './pages/InvitationsPage'
import SettingsPage from './pages/SettingsPage'
import AcceptInvitePage from './pages/AcceptInvitePage'
import NotFoundPage from './pages/NotFoundPage'
import PageBoundary from './components/PageBoundary'

export default function App() {
  return (
    <PageBoundary>
    <Routes>
      <Route path="/login" element={<LoginPage />} />
      <Route path="/register" element={<RegisterPage />} />
      <Route path="/invite/:token" element={<AcceptInvitePage />} />

      <Route element={<Layout />}>
        <Route index element={<Navigate to="/trees" replace />} />
        <Route path="/trees" element={<RequireAuth><TreesPage /></RequireAuth>} />
        <Route path="/trees/:treeId" element={<TreeShell />}>
          <Route index element={<TreeViewPage />} />
          <Route path="people" element={<MembersPage />} />
          <Route path="people/new" element={<MemberFormPage />} />
          <Route path="people/:memberId" element={<MemberProfilePage />} />
          <Route path="people/:memberId/edit" element={<MemberFormPage />} />
          <Route path="invitations" element={<InvitationsPage />} />
          <Route path="settings" element={<SettingsPage />} />
        </Route>
        <Route path="*" element={<NotFoundPage />} />
      </Route>
    </Routes>
    </PageBoundary>
  )
}
