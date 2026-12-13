import { APP_NAME } from '../../app/config'
import { LogoMark } from '../../design/Logo'

/** Brand mark above the auth windows. lang="en" keeps the Latin "I" when uppercased in Turkish. */
export function AuthBrand() {
  return (
    <div className="flex flex-col items-center text-center" lang="en">
      <LogoMark size={72} className="mb-2 drop-shadow-[0_0_14px_#38bdf8]" />
      <p className="text-3xl font-extrabold tracking-[0.45em] text-sky-100 uppercase drop-shadow-[0_0_14px_var(--glow)] sm:text-4xl">{APP_NAME}</p>
      <p className="mt-1 text-xs tracking-[0.3em] text-sky-300/70 uppercase">Level up · Awaken</p>
    </div>
  )
}
