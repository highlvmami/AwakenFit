/** G6 — steps of the Awakening onboarding, in order. */
export const ONBOARDING_STEPS = ['awaken', 'health', 'hunter', 'character', 'system', 'quest'] as const
export type OnboardingStep = (typeof ONBOARDING_STEPS)[number] | 'done'

interface GateState { onboardingEnabled: boolean; onboardingCompletedAt: string | null; healthNoticeAcceptedAt: string | null }

/**
 * Where to start, or null when nothing needs showing.
 * The health notice is required even when the admin turned the onboarding off.
 */
export function onboardingStep(s: GateState, forced = false): OnboardingStep | null {
  if (forced) return 'awaken'
  if (s.onboardingEnabled && !s.onboardingCompletedAt) return 'awaken'
  if (!s.healthNoticeAcceptedAt) return 'health'
  return null
}
