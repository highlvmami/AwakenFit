import { fireEvent, render, screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { SystemWindow } from './SystemWindow'

describe('SystemWindow (A1)', () => {
  it('renders the title in System brackets with its content', () => {
    render(<SystemWindow title="Görev Tamamlandı">+10 XP</SystemWindow>)
    expect(screen.getByRole('heading', { name: '[Görev Tamamlandı]' })).toBeInTheDocument()
    expect(screen.getByText('+10 XP')).toBeInTheDocument()
  })

  it('modal windows are labelled dialogs that close on Escape', () => {
    const onClose = vi.fn()
    render(<SystemWindow modal title="Seviye Atladınız" onClose={onClose} />)
    expect(screen.getByRole('dialog', { name: '[Seviye Atladınız]' })).toBeInTheDocument()
    fireEvent.keyDown(window, { key: 'Escape' })
    expect(onClose).toHaveBeenCalledOnce()
  })

  it('without onClose the window cannot be dismissed (forced update)', () => {
    render(<SystemWindow modal title="Zorunlu" />)
    fireEvent.keyDown(window, { key: 'Escape' })
    expect(screen.getByRole('dialog')).toBeInTheDocument()
  })

  it('exposes the variant for styling', () => {
    render(<SystemWindow title="x" variant="danger" />)
    expect(screen.getByRole('region')).toHaveAttribute('data-variant', 'danger')
  })
})
