import { describe, expect, it } from 'vitest'
import { compareVersions, evaluateNative, isWebUpdateAvailable, parseVersion } from './versionPolicy'

// Same cases as backend AwakenFit.Tests/Domain/UpdatePolicyTests.cs so both sides agree.
describe('versionPolicy', () => {
  it.each([
    ['1.2.3', [1, 2, 3]],
    ['v2.0', [2, 0, 0]],
    ['3', [3, 0, 0]],
    ['1.4.0-beta+5', [1, 4, 0]],
  ])('parses %s', (input, expected) => expect(parseVersion(input)).toEqual(expected))

  it.each([null, '', 'a.b.c', '1.2.3.4', '1.-2.0'])('rejects %s', (input) => expect(parseVersion(input)).toBeNull())

  it('compares numerically, not lexically', () => {
    expect(compareVersions('1.10.0', '1.9.9')).toBe(1)
    expect(compareVersions('1.0.0', '1.0.1')).toBe(-1)
    expect(compareVersions('2.0.0', '2.0')).toBe(0)
  })

  it.each([
    ['0.1.0', '0.1.1', true],
    ['0.2.0', '0.1.9', false],
    ['0.1.0', '0.1.0', false],
    ['garbage', '0.1.0', true],
    ['0.1.0', 'garbage', false],
  ])('web update %s -> %s = %s', (client, server, expected) => expect(isWebUpdateAvailable(client, server)).toBe(expected))

  it.each([
    ['1.0.0', '1.0.0', '1.0.0', 'none'],
    ['1.0.0', '1.0.0', '1.1.0', 'optional'],
    ['1.0.0', '1.1.0', '1.2.0', 'required'],
    ['1.2.0', '1.1.0', '1.2.0', 'none'],
    ['not-a-version', '9.0.0', '9.0.0', 'none'],
  ])('native %s (min %s, latest %s) = %s', (installed, min, latest, expected) =>
    expect(evaluateNative(installed, min, latest)).toBe(expected))
})
