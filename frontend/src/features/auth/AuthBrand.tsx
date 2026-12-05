import { APP_NAME } from '../../app/config'

/** Brand mark above the auth windows. lang="en" keeps the Latin "I" when uppercased in Turkish. */
export function AuthBrand() {
  return (
    <div className="text-center" lang="en">
      <p className="text-3xl font-extrabold tracking-[0.45em] text-sky-100 uppercase drop-shadow-[0_0_14px_var(--glow)] sm:text-4xl">{APP_NAME}</p>
      <p className="mt-1 text-xs tracking-[0.3em] text-sky-300/70 uppercase">Level up · Awaken</p>
    </div>
  )
}
