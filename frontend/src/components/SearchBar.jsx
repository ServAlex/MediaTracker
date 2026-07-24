const STATUS_OPTIONS = ['to_watch', 'watching', 'done']

export default function SearchBar({ value, onChange, status, onStatusChange }) {
  return (
    <div className="search-container">
      <input
        type="text"
        className="search-bar"
        placeholder="Search by name or tag..."
        value={value}
        onChange={(e) => onChange(e.target.value)}
      />
      <select value={status} onChange={(e) => onStatusChange(e.target.value)}>
        {STATUS_OPTIONS.map((opt) => (
          <option key={opt} value={opt}>
            {opt}
          </option>
        )).concat([(
          <option key='all' value={''}>
            All
          </option>
        )])}
      </select>
    </div>
  )
}
