import { useEffect, useState } from 'react';
import { api, list } from '../api/client';
import { useLoad, Banner, Badge } from '../ui';
import { Crud, Hero, get } from './Crud';

export function Admin() {
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');

  const rulesSummary = useLoad(signal => get('/alert-rules', { includeInactive: true }, signal));
  const usersSummary = useLoad(signal => get('/users', undefined, signal));

  const locationData = useLoad(signal => get('/locations', undefined, signal));
  const locations = list(locationData.data);
  const regions = [...new Set(locations.map(l => l.region).filter(Boolean))];

  // without locations the Location and Region dropdowns are empty, so say why
  useEffect(() => {
    if (locationData.error) setError(`Could not load locations: ${locationData.error}`);
  }, [locationData.error]);

  const rules = list(rulesSummary.data);
  const users = list(usersSummary.data);
  const activeRules = rules.filter(r => r.isActive).length;
  const criticalRules = rules.filter(r => r.severity === 'Critical').length;

  const toggle = async (rule, reload) => {
    try {
      await api.put(`/alert-rules/${rule.ruleId}`, { ...rule, isActive: !rule.isActive });
      setError('');
      setNotice(`${rule.ruleName} turned ${!rule.isActive ? 'on' : 'off'}.`);
      reload();
      rulesSummary.reload();
    } catch (e) {
      setError(e.message);
    }
  };

  return (
    <>
      <Hero
        kicker="Administration"
        title="Rules and users"
        text="Configure weather alert threshold rules and manage role based user access."
      />

      <section>
        <div className="flex items-center justify-between mb-3">
          <h2>Summary</h2>
          <span className="text-xs text-[#ece3d1]/60">Admin only configuration</span>
        </div>
        <div className="kpi-grid">
          <div className="kpi-card info">
            <div className="kpi-top">
              <span className="kpi-label">Alert rules</span>
              <span className="kpi-icon info" aria-hidden="true">⚙</span>
            </div>
            <div className="kpi-bottom">
              <div className="kpi-value">{rules.length}</div>
              <span className="kpi-hint">Configured rules</span>
            </div>
          </div>
          <div className="kpi-card safe">
            <div className="kpi-top">
              <span className="kpi-label">Active rules</span>
              <span className="kpi-icon safe" aria-hidden="true">✓</span>
            </div>
            <div className="kpi-bottom">
              <div className="kpi-value">{activeRules}</div>
              <span className="kpi-hint">Currently evaluating</span>
            </div>
          </div>
          <div className="kpi-card critical">
            <div className="kpi-top">
              <span className="kpi-label">Critical rules</span>
              <span className="kpi-icon critical" aria-hidden="true">!</span>
            </div>
            <div className="kpi-bottom">
              <div className="kpi-value">{criticalRules}</div>
              <span className="kpi-hint">High priority triggers</span>
            </div>
          </div>
          <div className="kpi-card info">
            <div className="kpi-top">
              <span className="kpi-label">Users</span>
              <span className="kpi-icon info" aria-hidden="true">◎</span>
            </div>
            <div className="kpi-bottom">
              <div className="kpi-value">{users.length}</div>
              <span className="kpi-hint">Registered accounts</span>
            </div>
          </div>
        </div>
      </section>

      <Banner text={notice} tone="success" onClose={() => setNotice('')} />
      <Banner text={error} onClose={() => setError('')} />

      <div className="admin-split">
        <Crud
          title="Alert rules"
          path="/alert-rules"
          idKey="ruleId"
          listParams={{ includeInactive: true }}
          onChange={rulesSummary.reload}
          canDelete={false}
          cols={['code', 'ruleName', 'condition', 'thresholdMargin', 'severity', 'isActive']}
          render={{
            thresholdMargin: v => <span className="range-pill">{v}</span>,
            severity: v => <Badge value={v} />,
            isActive: v => <Badge value={v} />
          }}
          fields={[
            ['code'],
            ['ruleName'],
            ['condition', ['Heat', 'Cold', 'HumidHigh', 'HumidLow', 'StaleData']],
            ['metric', [['', 'None (StaleData)'], ['Temperature', 'Temperature'], ['Humidity', 'Humidity']], { required: false }],
            ['operator', [['', 'None (StaleData)'], ['GreaterThan', '>'], ['GreaterThanOrEqual', '>='], ['LessThan', '<'], ['LessThanOrEqual', '<=']], { required: false }],
            ['thresholdMargin', 'number'],
            ['sustainedHours', 'number'],
            ['horizonHours', 'number'],
            ['evaluationSource', ['Forecast', 'Actual', 'Both']],
            ['severity', ['Warning', 'Critical']],
            ['isActive', [['true', 'Active'], ['false', 'Off']]]
          ]}
          normalize={(v, edit) => ({
            ...v,
            code: edit.code || v.code,
            version: edit.version || 1,
            metric: v.condition === 'StaleData' ? null : v.metric,
            operator: v.condition === 'StaleData' ? null : v.operator
          })}
          extra={(r, reload) => (
            <button
              type="button"
              className={`btn-sm ${r.isActive ? 'btn-toggle-off' : 'btn-toggle-on'}`}
              onClick={() => toggle(r, reload)}
            >
              {r.isActive ? 'Turn off' : 'Turn on'}
            </button>
          )}
        />

        <Crud
          title="Users"
          path="/users"
          onChange={usersSummary.reload}
          canDelete={false}
          canEdit={false}
          cols={['username', 'role']}
          render={{ role: v => <Badge value={v} /> }}
          fields={[
            ['username'],
            ['password', 'password'],
            ['role', ['Operator', 'RegionalManager', 'Admin']],
            ['locationId', [['', 'Choose for Operator only'], ...locations.map(l => [l.id, l.name])], { required: false }],
            ['region', [['', 'Choose for Regional Manager only'], ...regions], { required: false }]
          ]}
          // send only what the chosen role needs
          normalize={v => ({
            ...v,
            locationId: v.role === 'Operator' && v.locationId ? v.locationId : null,
            region: v.role === 'RegionalManager' && v.region ? v.region : null
          })}
        />
      </div>
    </>
  );
}
