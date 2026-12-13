import { createBrowserRouter, Outlet } from 'react-router-dom'
import { AdminAudit } from '../features/admin/AdminAudit'
import { AdminDashboard } from '../features/admin/AdminDashboard'
import { AdminErrors } from '../features/admin/AdminErrors'
import { AdminFlags } from '../features/admin/AdminFlags'
import { AdminLayout } from '../features/admin/AdminLayout'
import { AdminMaintenance } from '../features/admin/AdminMaintenance'
import { AdminUsers } from '../features/admin/AdminUsers'
import { AdminVersion } from '../features/admin/AdminVersion'
import { LoginPage } from '../features/auth/LoginPage'
import { RegisterPage } from '../features/auth/RegisterPage'
import { RedirectIfAuthenticated, RequireAuth, RequireStaff } from '../features/auth/RequireAuth'
import { HomePage } from '../features/home/HomePage'
import { SessionsPage } from '../features/sessions/SessionsPage'
import { AdminExercises, AdminReviews, AdminRules, AdminSports, AdminTemplates } from '../features/admin/AdminTraining'
import { HistoryPage, WorkoutDetailPage } from '../features/training/HistoryPages'
import { ExerciseDetailPage, LibraryPage } from '../features/training/LibraryPages'
import { LoggerPage } from '../features/training/LoggerPage'
import { TrainingSettingsPage } from '../features/training/TrainingSettingsPage'
import { TrainPage } from '../features/training/TrainPage'
import { PlanPage } from '../features/plan/PlanPage'
import { AdminBalance } from '../features/admin/AdminProgress'
import { AdminContent, AdminMotivationBalance } from '../features/admin/AdminMotivation'
import { AchievementsPage, ChainsPage, GoalsPage, QuestsPage, ReportPage } from '../features/quests/QuestsPages'
import { ProfilePage } from '../features/progress/ProfilePage'
import { AccountSettingsPage, BodyPage, ProfileEditPage, RecordsPage, StatDetailPage } from '../features/progress/ProfileSubPages'
import { SystemNotifications } from '../system-ui/SystemNotifications'
import { AppLayout } from './AppLayout'
import { BootGate } from './BootGate'
import { useUiPrefsSync } from '../features/ui/hooks'
import { AppearancePage } from '../features/ui/AppearancePage'
import { AdminInterface } from '../features/admin/AdminInterface'
import { CharacterEditorPage } from '../features/character/CharacterEditorPage'
import { ShowcasePage } from '../features/character/ShowcasePage'
import { AdminCharacter } from '../features/admin/AdminCharacter'
import { NotFoundPage } from './NotFoundPage'
import { FriendsPage } from '../features/social/FriendsPage'
import { ComparePage, UserProfilePage } from '../features/social/ProfilePages'
import { ChatListPage, ChatPage, ChatWithPage } from '../features/social/ChatPages'
import { FeedPage } from '../features/social/FeedPage'
import { PrivacyPage } from '../features/social/PrivacyPage'
import { JoinPage } from '../features/social/JoinPage'
import { NotificationSettingsPage, NotificationsPage } from '../features/notifications/NotificationsPage'
import { AdminModeration, AdminSocial } from '../features/admin/AdminSocial'
import { InventoryPage } from '../features/economy/InventoryPage'
import { CollectionPage } from '../features/economy/CollectionPage'
import { MarketPage } from '../features/economy/MarketPage'
import { CombatPage } from '../features/combat/CombatPage'
import { AdminCombat } from '../features/admin/AdminCombat'
import { AdminEconomy } from '../features/admin/AdminEconomy'
import { AdminAnnouncements, AdminBulkGrants, AdminOperations, AdminStats, AdminSupport } from '../features/admin/AdminOps'
import { SupportPage, SupportTicketPage } from '../features/ops/SupportPages'
import { ChallengesPage, GuildPage, LeaderboardsPage, PvpPage } from '../features/competition/CompetitionPages'
import { SeasonsPage } from '../features/seasons/SeasonsPage'
import { BodyProgressPage } from '../features/advanced/BodyProgressPage'
import { AdminAdvancedTraining, AdminCompetition, AdminSeasons } from '../features/admin/AdminStages'

function Root() {
  useUiPrefsSync()
  return (
    <BootGate>
      <Outlet />
      <SystemNotifications />
    </BootGate>
  )
}

export const routes = [
  {
    element: <Root />,
    children: [
      { path: '/login', element: <RedirectIfAuthenticated><LoginPage /></RedirectIfAuthenticated> },
      { path: '/register', element: <RedirectIfAuthenticated><RegisterPage /></RedirectIfAuthenticated> },
      { path: '/join/:code', element: <JoinPage /> },
      {
        element: <RequireAuth><AppLayout /></RequireAuth>,
        children: [
          { path: '/', element: <HomePage /> },
          { path: '/settings/sessions', element: <SessionsPage /> },
          { path: '/settings/training', element: <TrainingSettingsPage /> },
          { path: '/train', element: <TrainPage /> },
          { path: '/train/log', element: <LoggerPage /> },
          { path: '/train/plan', element: <PlanPage /> },
          { path: '/history', element: <HistoryPage /> },
          { path: '/history/:id', element: <WorkoutDetailPage /> },
          { path: '/library', element: <LibraryPage /> },
          { path: '/library/:id', element: <ExerciseDetailPage /> },
          { path: '/profile', element: <ProfilePage /> },
          { path: '/character', element: <CharacterEditorPage /> },
          { path: '/u/:userName/character', element: <ShowcasePage /> },
          { path: '/profile/edit', element: <ProfileEditPage /> },
          { path: '/profile/stats/:code', element: <StatDetailPage /> },
          { path: '/profile/body', element: <BodyPage /> },
          { path: '/profile/records', element: <RecordsPage /> },
          { path: '/settings/account', element: <AccountSettingsPage /> },
          { path: '/settings/appearance', element: <AppearancePage /> },
          { path: '/quests', element: <QuestsPage /> },
          { path: '/quests/achievements', element: <AchievementsPage /> },
          { path: '/quests/chains', element: <ChainsPage /> },
          { path: '/quests/goals', element: <GoalsPage /> },
          { path: '/quests/report', element: <ReportPage /> },
          { path: '/inventory', element: <InventoryPage /> },
          { path: '/market', element: <MarketPage /> },
          { path: '/collection', element: <CollectionPage /> },
          { path: '/combat', element: <CombatPage /> },
          { path: '/feed', element: <FeedPage /> },
          { path: '/friends', element: <FriendsPage /> },
          { path: '/u/:userName', element: <UserProfilePage /> },
          { path: '/u/:userName/compare', element: <ComparePage /> },
          { path: '/chat', element: <ChatListPage /> },
          { path: '/chat/with/:userName', element: <ChatWithPage /> },
          { path: '/chat/:id', element: <ChatPage /> },
          { path: '/notifications', element: <NotificationsPage /> },
          { path: '/settings/notifications', element: <NotificationSettingsPage /> },
          { path: '/settings/privacy', element: <PrivacyPage /> },
          { path: '/support', element: <SupportPage /> },
          { path: '/guild', element: <GuildPage /> },
          { path: '/leaderboards', element: <LeaderboardsPage /> },
          { path: '/pvp', element: <PvpPage /> },
          { path: '/challenges', element: <ChallengesPage /> },
          { path: '/seasons', element: <SeasonsPage /> },
          { path: '/profile/measurements', element: <BodyProgressPage /> },
          { path: '/support/:id', element: <SupportTicketPage /> },
          {
            path: '/admin',
            element: <RequireStaff><AdminLayout /></RequireStaff>,
            children: [
              { index: true, element: <AdminDashboard /> },
              { path: 'users', element: <AdminUsers /> },
              { path: 'audit', element: <AdminAudit /> },
              { path: 'flags', element: <AdminFlags /> },
              { path: 'version', element: <AdminVersion /> },
              { path: 'maintenance', element: <AdminMaintenance /> },
              { path: 'errors', element: <AdminErrors /> },
              { path: 'reviews', element: <AdminReviews /> },
              { path: 'sports', element: <AdminSports /> },
              { path: 'exercises', element: <AdminExercises /> },
              { path: 'templates', element: <AdminTemplates /> },
              { path: 'rules', element: <AdminRules /> },
              { path: 'balance', element: <AdminBalance /> },
              { path: 'content', element: <AdminContent /> },
              { path: 'motivation-balance', element: <AdminMotivationBalance /> },
              { path: 'interface', element: <AdminInterface /> },
              { path: 'character', element: <AdminCharacter /> },
              { path: 'economy', element: <AdminEconomy /> },
              { path: 'combat', element: <AdminCombat /> },
              { path: 'moderation', element: <AdminModeration /> },
              { path: 'social', element: <AdminSocial /> },
              { path: 'stats', element: <AdminStats /> },
              { path: 'competition', element: <AdminCompetition /> },
              { path: 'advanced-training', element: <AdminAdvancedTraining /> },
              { path: 'seasons', element: <AdminSeasons /> },
              { path: 'announcements', element: <AdminAnnouncements /> },
              { path: 'bulk-grants', element: <AdminBulkGrants /> },
              { path: 'support', element: <AdminSupport /> },
              { path: 'operations', element: <AdminOperations /> },
            ],
          },
        ],
      },
      { path: '*', element: <NotFoundPage /> },
    ],
  },
]

export const createRouter = () => createBrowserRouter(routes)
