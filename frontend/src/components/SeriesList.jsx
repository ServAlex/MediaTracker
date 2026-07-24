export default function SeriesList({ items, onEdit, onDelete }) {
  if (items.length === 0) {
    return <p>No series found.</p>
  }

  return (
    <ul className="series-list">
      {items.map((item) => (
        // item.id (a UUID from Postgres) is a stable, unique key - never use
        // the array index here, since reordering/filtering would then cause
        // React to misidentify which row is which.
        <li key={item.id} className="series-item">
          <div className="series-item-header">
            <strong>{item.name}</strong>
            <span className={`status status-${item.status}`}>{item.status}</span>
          </div>

          {item.source_name && <div className="source">{item.source_name}</div>}

          {item.hashtags.length > 0 && (
            <div className="tags">
              {item.hashtags.map((tag) => (
                <span key={tag} className="tag">
                  #{tag}
                </span>
              ))}
            </div>
          )}

          {item.link && (
            <a href={item.link} target="_blank" rel="noreferrer">
              Link
            </a>
          )}

          <div className="item-actions">
            <button onClick={() => onEdit(item)}>Edit</button>
            <button onClick={() => onDelete(item.id)}>Delete</button>
          </div>
        </li>
      ))}
    </ul>
  )
}
