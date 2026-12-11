import { relative } from './format';

describe('relative', () => {
  const now = Date.parse('2026-12-01T12:00:00Z');
  it('formats future and past', () => {
    expect(relative('2026-12-01T12:45:00Z', now)).toBe('in 45m');
    expect(relative('2026-12-01T09:30:00Z', now)).toBe('2h 30m ago');
    expect(relative('2026-11-29T10:00:00Z', now)).toBe('2d 2h ago');
    expect(relative('2026-12-01T12:00:20Z', now)).toBe('now');
  });
});
