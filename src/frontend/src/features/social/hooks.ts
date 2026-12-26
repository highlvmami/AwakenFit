import { useInfiniteQuery, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { translateError } from '../../lib/apiError'
import { notify } from '../../system-ui/notificationStore'
import { CHAT_KEY, SOCIAL_KEY } from './realtime'
import { chatApi, feedApi, socialApi } from './socialApi'
import type { Friends } from './types'

export const FEED_KEY = ['feed'] as const

export const useFriends = () => useQuery({ queryKey: [...SOCIAL_KEY, 'friends'], queryFn: socialApi.friends, staleTime: 30_000 })
export const usePublicProfile = (userName: string) =>
  useQuery({ queryKey: [...SOCIAL_KEY, 'profile', userName.toLowerCase()], queryFn: () => socialApi.profile(userName), retry: false })
export const useCompare = (userName: string) =>
  useQuery({ queryKey: [...SOCIAL_KEY, 'compare', userName.toLowerCase()], queryFn: () => socialApi.compare(userName), retry: false })
export const useInvite = () => useQuery({ queryKey: [...SOCIAL_KEY, 'invite'], queryFn: socialApi.invite })
export const usePrivacy = () => useQuery({ queryKey: [...SOCIAL_KEY, 'privacy'], queryFn: socialApi.privacy })

export const useChatInfo = (enabled = true) =>
  useQuery({ queryKey: [...CHAT_KEY, 'info'], queryFn: chatApi.info, staleTime: 30_000, refetchInterval: 120_000, enabled })
export const useConversations = () => useQuery({ queryKey: [...CHAT_KEY, 'conversations'], queryFn: chatApi.conversations })
export const useConversation = (id: string) => useQuery({ queryKey: [...CHAT_KEY, 'conversation', id], queryFn: () => chatApi.get(id), retry: false })
export const useMessages = (id: string) => useInfiniteQuery({
  queryKey: [...CHAT_KEY, 'messages', id],
  queryFn: ({ pageParam }) => chatApi.messages(id, pageParam),
  initialPageParam: undefined as string | undefined,
  getNextPageParam: (last) => (last.hasMore && last.items.length ? last.items[0].sentAt : undefined),
})

export const useFeed = (user?: string) => useInfiniteQuery({
  queryKey: [...FEED_KEY, user ?? ''],
  queryFn: ({ pageParam }) => feedApi.page(pageParam, user),
  initialPageParam: undefined as string | undefined,
  getNextPageParam: (last) => (last.hasMore && last.items.length ? last.items[last.items.length - 1].createdAt : undefined),
})

/** Friend actions all answer with the new friends list; profile and feed views follow. */
export function useFriendAction<A>(fn: (arg: A) => Promise<Friends>, success?: string) {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: fn,
    onSuccess: (d) => {
      qc.setQueryData([...SOCIAL_KEY, 'friends'], d)
      void qc.invalidateQueries({ queryKey: [...SOCIAL_KEY, 'profile'] })
      void qc.invalidateQueries({ queryKey: FEED_KEY })
      void qc.invalidateQueries({ queryKey: [...CHAT_KEY, 'conversations'] })
      if (success) notify({ variant: 'success', title: success })
    },
    onError: (e) => notify({ variant: 'danger', title: translateError(e) }, 'danger'),
  })
}
