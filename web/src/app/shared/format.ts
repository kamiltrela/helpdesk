/** "in 3h 20m" / "2d ago" style relative times. */
export function relative(iso: string, now = Date.now()): string {
  const diff = new Date(iso).getTime() - now;
  const abs = Math.abs(diff);
  const m = Math.round(abs / 60_000);
  let s: string;
  if (m < 1) s = 'now';
  else if (m < 60) s = `${m}m`;
  else if (m < 60 * 24) s = `${Math.floor(m / 60)}h${m % 60 ? ` ${m % 60}m` : ''}`;
  else s = `${Math.floor(m / 1440)}d${Math.floor((m % 1440) / 60) ? ` ${Math.floor((m % 1440) / 60)}h` : ''}`;
  if (s === 'now') return s;
  return diff >= 0 ? `in ${s}` : `${s} ago`;
}
