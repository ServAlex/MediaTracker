export default function SearchBar({ value, onChange }) {
  return (
    <input
      type="text"
      className="search-bar"
      placeholder="Search by name or tag..."
      value={value}
      onChange={(e) => onChange(e.target.value)}
    />
  )
}
