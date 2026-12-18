/**
 * a line chart of reading values
 * used by both the recent device history and the range explorer
 */
export default function Timeline({ entries }) {
  if (entries.length < 2) {
    return <p className="empty-note">Not enough readings to draw a timeline yet.</p>;
  }

  const width = 300;
  const height = 80;
  const pad = 4;

  const values = entries.map((e) => e.value);
  const min = Math.min(...values);
  const max = Math.max(...values);
  const span = max - min || 1;

  const points = entries
    .map((e, i) => {
      const x = pad + (i / (entries.length - 1)) * (width - pad * 2);
      const y = height - pad - ((e.value - min) / span) * (height - pad * 2);
      return `${x.toFixed(1)},${y.toFixed(1)}`;
    })
    .join(" ");

  return (
    <div>
      <svg viewBox={`0 0 ${width} ${height}`} className="history-chart" role="img" aria-label="Timeline of readings">
        <polyline points={points} fill="none" stroke="var(--accent)" strokeWidth="1.5" />
      </svg>
      <div className="history-chart__range">
        <span>min {min}</span>
        <span>max {max}</span>
      </div>
    </div>
  );
}