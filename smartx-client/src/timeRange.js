// <input type="datetime-local"> reads and writes local time as YYYY-MM-DDTHH:mm, with no seconds
// and no time zone
export function toLocalInputValue(date) {
  const pad = (n) => String(n).padStart(2, "0");
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`;
}

// the control only has minute resolution, so the end is rounded up to the next minute
// so that the newest readings, from the last seconds of the current minute, don't fall outside the range
export function rangeEndingNow(minutes) {
  const now = new Date();
  return {
    from: toLocalInputValue(new Date(now.getTime() - minutes * 60_000)),
    to: toLocalInputValue(new Date(now.getTime() + 60_000)),
  };
}