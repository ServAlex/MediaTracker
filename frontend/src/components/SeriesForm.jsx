import { useState, useEffect } from 'react'

const STATUS_OPTIONS = ['to_watch', 'watching', 'done']

// initialValue is null in "add" mode, or an existing series object in "edit" mode.
export default function SeriesForm({ initialValue, onSubmit, onCancel }) {
  const [name, setName] = useState('')
  const [sourceName, setSourceName] = useState('')
  const [hashtagsInput, setHashtagsInput] = useState('')
  const [link, setLink] = useState('')
  const [status, setStatus] = useState('to_watch')

  // Whenever the thing we're editing changes (a different item picked, or
  // switched back to "add" mode), reset the form fields to match it.
  // This is the classic "sync local state from a prop" use case for useEffect.
  useEffect(() => {
    if (initialValue) {
      setName(initialValue.name)
      setSourceName(initialValue.source_name || '')
      setHashtagsInput((initialValue.hashtags || []).join(', '))
      setLink(initialValue.link || '')
      setStatus(initialValue.status)
    } else {
      setName('')
      setSourceName('')
      setHashtagsInput('')
      setLink('')
      setStatus('to_watch')
    }
  }, [initialValue])

  function handleSubmit(e) {
    e.preventDefault()

    const hashtags = hashtagsInput
      .split(',')
      .map((tag) => tag.trim())
      .filter(Boolean)

    onSubmit({
      name,
      source_name: sourceName || null,
      hashtags,
      link: link || null,
      status,
    })
  }

  return (
    <form onSubmit={handleSubmit} className="series-form">
      <h3>{initialValue ? 'Edit series' : 'Add series'}</h3>

      <label>
        Name
        <input value={name} onChange={(e) => setName(e.target.value)} required />
      </label>

      <label>
        Source
        <input value={sourceName} onChange={(e) => setSourceName(e.target.value)} />
      </label>

      <label>
        Hashtags (comma-separated)
        <input
          value={hashtagsInput}
          onChange={(e) => setHashtagsInput(e.target.value)}
          placeholder="scifi, thriller"
        />
      </label>

      <label>
        Link
        <input value={link} onChange={(e) => setLink(e.target.value)} />
      </label>

      <label>
        Status
        <select value={status} onChange={(e) => setStatus(e.target.value)}>
          {STATUS_OPTIONS.map((opt) => (
            <option key={opt} value={opt}>
              {opt}
            </option>
          ))}
        </select>
      </label>

      <div className="form-actions">
        <button type="submit">{initialValue ? 'Save' : 'Add'}</button>
        {onCancel && (
          <button type="button" onClick={onCancel}>
            Cancel
          </button>
        )}
      </div>
    </form>
  )
}
