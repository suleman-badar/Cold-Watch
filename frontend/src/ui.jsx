import { useCallback, useEffect, useRef, useState } from 'react';

export function useLoad(fn, deps = []) {
  const [s, set] = useState({ loading: true });
  const abortRef = useRef();
  const load = useCallback(() => {
    abortRef.current?.abort();
    const controller = new AbortController();
    abortRef.current = controller;
    set({ loading: true });
    return fn(controller.signal).then(
      data => {
        if (!controller.signal.aborted) set({ data });
      },
      e => {
        if (!controller.signal.aborted && e?.name !== 'CanceledError' && e?.code !== 'ERR_CANCELED') {
          set({ error: e.message });
        }
      }
    );
  }, deps);
  useEffect(() => {
    load();
    return () => abortRef.current?.abort();
  }, [load]);
  return { ...s, reload: load, setData: f => set(p => ({ data: f(p.data) })) };
}

export function Banner({ text, tone = 'error', onClose }) {
  if (!text) return null;
  return (
    <p role={tone === 'success' ? 'status' : 'alert'} className={`banner ${tone === 'success' ? 'success' : ''}`}>
      <span>{text}</span>
      {onClose && <button type="button" className="btn-ghost btn-sm" onClick={onClose}>Dismiss</button>}
    </p>
  );
}

export function Badge({ value, label: text }) {
  if (value === undefined || value === null || value === '') return '—';
  const raw = text ?? (typeof value === 'boolean' ? (value ? 'Active' : 'Off') : String(value));
  return <span className={`tag ${raw}`}>{raw}</span>;
}

export function State({ s, children }) {
  const [hidden, setHidden] = useState();
  if (s.loading) {
    return (
      <div className="spinner-wrap" role="status" aria-label="Loading">
        <div className="spinner" />
        <span>Loading data…</span>
      </div>
    );
  }
  if (s.error) {
    return (
      <div>
        <Banner text={hidden === s ? '' : s.error} onClose={() => setHidden(s)} />
        <button type="button" className="btn-dark btn-sm" onClick={s.reload}>Try again</button>
      </div>
    );
  }
  return children(s.data);
}

export function Dialog({ label: ariaLabel, onClose, children }) {
  useEffect(() => {
    const onKey = e => { if (e.key === 'Escape') onClose?.(); };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [onClose]);
  return (
    <div className="dialog" role="dialog" aria-label={ariaLabel} onClick={e => { if (e.target === e.currentTarget) onClose?.(); }}>
      <div className="dialog-card">{children}</div>
    </div>
  );
}

const label = k => k.replace(/([A-Z])/g, ' $1').replace(/^./, x => x.toUpperCase()).replace(/ C$/, ' (°C)');
export const show = v => /^\d{4}-\d\d-\d\dT/.test(v) ? new Date(v).toLocaleString() : String(v ?? '');

export const Table = ({ rows, cols, actions, onRow, render = {}, emptyText = 'No records yet.' }) => !rows.length
  ? <div className="empty-state">{emptyText}</div>
  : (
    <div className="scroll">
      <table>
        <thead>
          <tr>
            {cols.map(c => <th key={c}>{label(c)}</th>)}
            {actions && <th className="text-right">Actions</th>}
          </tr>
        </thead>
        <tbody>
          {rows.map((r, i) => (
            <tr key={r.id ?? r.ruleId ?? i} className={onRow ? 'clickable' : ''} onClick={() => onRow?.(r)}>
              {cols.map(c => <td key={c}>{render[c] ? render[c](r[c], r) : show(r[c])}</td>)}
              {actions && (
                <td onClick={e => e.stopPropagation()}>
                  <div className="table-actions">{actions(r)}</div>
                </td>
              )}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );

// field: [name, type or array of options, settings]; an option is a value or [value, label]
// selects are required unless the field's settings say { required: false }
export function Form({ title, fields, initial = {}, submitLabel = 'Save', onSave, onClose }) {
  const [error, setError] = useState(''), [busy, setBusy] = useState(false);

  useEffect(() => {
    if (!onClose) return;
    const onKey = e => { if (e.key === 'Escape') onClose(); };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [onClose]);

  async function submit(e) {
    e.preventDefault(); setBusy(true); setError('');
    const v = Object.fromEntries(new FormData(e.target));
    fields.forEach(([n, t]) => {
      if (t === 'number' || (n.endsWith('Id') && v[n] !== '' && !Number.isNaN(+v[n]))) v[n] = +v[n];
      if (n === 'isActive') v[n] = v[n] === 'true';
      if ((n === 'metric' || n === 'operator') && v[n] === '') v[n] = null;
    });
    try { await onSave(v); onClose?.(); } catch (x) { setError(x.message); setBusy(false); }
  }

  return (
    <div className="modal" onClick={e => { if (e.target === e.currentTarget) onClose?.(); }}>
      <form className={fields.length > 4 ? 'wide' : ''} onSubmit={submit}>
        <div className="modal-head">
          <h2>{title}</h2>
          {onClose && <button type="button" className="btn-ghost btn-sm" onClick={onClose} aria-label="Close">✕</button>}
        </div>
        <div className="modal-fields">
          {fields.map(([n, t = 'text', settings = {}], idx) => (
            <label key={n}>
              {label(n)}
              {Array.isArray(t) ? (
                <select name={n} defaultValue={initial[n] !== undefined && initial[n] !== null ? String(initial[n]) : ''} autoFocus={idx === 0} required={settings.required ?? true}>
                  {t.map(o => { const [v, l] = [].concat(o); return <option key={v} value={v}>{l ?? v}</option>; })}
                </select>
              ) : (
                <input
                  name={n}
                  type={t}
                  step="any"
                  autoFocus={idx === 0}
                  min={n === 'capacity' || n === 'quantity' ? 0.01 : undefined}
                  defaultValue={initial[n]}
                  required={n !== 'note' && n !== 'overrideReason'}
                />
              )}
            </label>
          ))}
        </div>
        <Banner text={error} onClose={() => setError('')} />
        <div className="actions">
          {onClose && <button type="button" className="btn-secondary" onClick={onClose}>Cancel</button>}
          <button type="submit" className="btn-dark" disabled={busy}>{busy ? 'Saving…' : submitLabel}</button>
        </div>
      </form>
    </div>
  );
}
