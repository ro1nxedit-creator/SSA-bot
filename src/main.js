const TAURI_INVOKE = window.__TAURI__?.core?.invoke;
const isDesktop = typeof TAURI_INVOKE === 'function';
const DEMO_KEY = 'oasis-control-demo-v2';
const $ = (selector) => document.querySelector(selector);

const iconPaths = {
  logo: '<path d="M12 2.7 14.2 8l5.4-2.2-2.2 5.4 5.3 2.2-5.3 2.2 2.2 5.4-5.4-2.2L12 24.3l-2.2-5.3-5.4 2.2 2.2-5.4-5.3-2.2 5.3-2.2-2.2-5.4 5.4 2.2L12 2.7Z"/><circle cx="12" cy="13.4" r="3.1"/><path d="M12 1v2M12 23v2M1 13.4h2M21 13.4h2"/>',
  dashboard: '<rect x="3" y="3" width="7" height="8" rx="1.7"/><rect x="14" y="3" width="7" height="5" rx="1.7"/><rect x="14" y="12" width="7" height="9" rx="1.7"/><rect x="3" y="15" width="7" height="6" rx="1.7"/>',
  users: '<path d="M16 21v-1.7a4.3 4.3 0 0 0-4.3-4.3H7.3A4.3 4.3 0 0 0 3 19.3V21"/><circle cx="9.5" cy="7" r="4"/><path d="M21 21v-1.7a4.3 4.3 0 0 0-3.2-4.2M16.8 3.2a4 4 0 0 1 0 7.6"/>',
  settings: '<circle cx="12" cy="12" r="3"/><path d="m19.4 15 .1.1a1.7 1.7 0 0 1-2.4 2.4l-.1-.1a1.7 1.7 0 0 0-2.9 1.2v.2a1.7 1.7 0 0 1-3.4 0v-.2a1.7 1.7 0 0 0-2.9-1.2l-.1.1a1.7 1.7 0 0 1-2.4-2.4l.1-.1a1.7 1.7 0 0 0-1.2-2.9H4a1.7 1.7 0 0 1 0-3.4h.2a1.7 1.7 0 0 0 1.2-2.9l-.1-.1a1.7 1.7 0 0 1 2.4-2.4l.1.1a1.7 1.7 0 0 0 2.9-1.2V2a1.7 1.7 0 0 1 3.4 0v.2a1.7 1.7 0 0 0 2.9 1.2l.1-.1a1.7 1.7 0 0 1 2.4 2.4l-.1.1a1.7 1.7 0 0 0 1.2 2.9h.2a1.7 1.7 0 0 1 0 3.4h-.2a1.7 1.7 0 0 0-1.2 2.9Z"/>',
  plus: '<path d="M12 5v14M5 12h14"/>',
  refresh: '<path d="M20 7v5h-5M4 17v-5h5"/><path d="M5.6 9a7 7 0 0 1 11.8-2L20 9M4 15l2.6 2a7 7 0 0 0 11.8-2"/>',
  search: '<circle cx="10.8" cy="10.8" r="6.3"/><path d="m16 16 4.2 4.2"/>',
  play: '<path d="m8 5 11 7-11 7V5Z"/>',
  stop: '<rect x="6" y="6" width="12" height="12" rx="2"/>',
  edit: '<path d="m15 5 4 4M4 20l4.4-.9L19 8.5a2.1 2.1 0 0 0-3-3L5.4 16.1 4 20Z"/>',
  trash: '<path d="M4 7h16M10 11v6M14 11v6M5.5 7l.8 13h11.4l.8-13M9 7V4h6v3"/>',
  close: '<path d="m18 6-12 12M6 6l12 12"/>',
  usersPlus: '<path d="M16 21v-1.7a4.3 4.3 0 0 0-4.3-4.3H7.3A4.3 4.3 0 0 0 3 19.3V21"/><circle cx="9.5" cy="7" r="4"/><path d="M19 8v6M16 11h6"/>',
  server: '<rect x="3" y="4" width="18" height="7" rx="2"/><rect x="3" y="13" width="18" height="7" rx="2"/><path d="M7 7.5h.01M7 16.5h.01M11 7.5h6M11 16.5h6"/>',
  activity: '<path d="M3 12h4l3-8 4 16 3-8h4"/>',
  info: '<circle cx="12" cy="12" r="9"/><path d="M12 11v5M12 8h.01"/>',
  bolt: '<path d="m13 2-3 8H5l6 12 3-8h5L13 2Z"/>',
  folder: '<path d="M3 7.5A2.5 2.5 0 0 1 5.5 5h4l2 2h7A2.5 2.5 0 0 1 21 9.5v8a2.5 2.5 0 0 1-2.5 2.5h-13A2.5 2.5 0 0 1 3 17.5v-10Z"/><path d="M3.5 10h17"/>',
  check: '<path d="m5 12 4 4L19 6"/>',
  alert: '<path d="M10.3 3.7 2.8 17a2 2 0 0 0 1.8 3h14.8a2 2 0 0 0 1.8-3L13.7 3.7a2 2 0 0 0-3.4 0Z"/><path d="M12 9v4M12 16h.01"/>',
  chevron: '<path d="m9 18 6-6-6-6"/>',
  back: '<path d="m15 18-6-6 6-6"/>',
};

const icon = (name, className = '') => `<svg class="${className}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">${iconPaths[name] || ''}</svg>`;
const escapeHtml = (value = '') => String(value).replace(/[&<>"']/g, (char) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[char]);
const wait = (ms) => new Promise((resolve) => setTimeout(resolve, ms));

const demoSeed = {
  accounts: [
    { id: 'demo-1', label: 'Main account', profile: 'Oasis-Main', loginName: 'sro_player01', character: 'Aether', server: 'iSRO · Zeus', mode: 'client' },
    { id: 'demo-2', label: 'Support character', profile: 'Oasis-Support', loginName: 'sro_support02', character: 'Lumen', server: 'iSRO · Zeus', mode: 'clientless' },
    { id: 'demo-3', label: 'Trade account', profile: 'Trade-Route', loginName: 'silk_trader03', character: 'Nomad', server: 'vSRO · Arcane', mode: 'client' },
  ],
  runningIds: [],
  enginePath: '',
};

let snapshot = { accounts: [], runningIds: [], engineReady: false, engineLabel: 'Checking engine…', enginePath: null };
let activeFilter = 'all';
let searchTerm = '';
let currentPage = 'dashboard';
let refreshTimer = null;

const appMarkup = `
  <div class="shell">
    <aside class="sidebar">
      <div class="brand">
        <div class="brand-mark">${icon('logo')}</div>
        <div class="brand-copy">
          <div class="brand-name">Oasis Control</div>
          <div class="brand-caption">MULTI-ACCOUNT DESKTOP</div>
        </div>
      </div>
      <div class="nav-caption">BOT MANAGEMENT</div>
      <nav class="nav-list" aria-label="Main navigation">
        <button class="nav-link active" type="button" data-page="dashboard">${icon('dashboard')}<span>Accounts</span><b class="nav-count" id="nav-count">0</b></button>
        <button class="nav-link" type="button" data-page="settings">${icon('settings')}<span>Settings</span></button>
      </nav>
      <div class="sidebar-spacer"></div>
      <div class="engine-card">
        <div class="engine-card-top"><span class="engine-card-label">Engine status</span><span class="engine-light" id="engine-light"></span></div>
        <div class="engine-card-title" id="engine-title">Checking…</div>
        <div class="engine-card-note" id="engine-note">OasisBot runs as a separate engine for each profile.</div>
      </div>
      <div class="sidebar-footer"><span>Oasis Control</span><span class="build-number">v0.1.0</span></div>
    </aside>

    <main class="main-shell">
      <header class="topbar">
        <div>
          <div class="breadcrumb"><span>Oasis Control</span>${icon('chevron')}<span class="crumb-current" id="breadcrumb-current">Accounts</span></div>
          <div class="topbar-title" id="topbar-title">Dashboard</div>
        </div>
        <div class="topbar-actions">
          <span class="runtime-chip" id="runtime-chip"><span class="tiny-dot"></span><span>OasisBot engine</span></span>
          <span class="demo-chip" id="demo-chip" hidden>Preview mode</span>
          <button class="top-icon-button" id="refresh-button" type="button" aria-label="Refresh data" title="Refresh data">${icon('refresh')}</button>
          <button class="user-avatar" id="settings-shortcut" type="button" aria-label="Settings" title="Settings">OC</button>
        </div>
      </header>

      <section class="page-content" id="dashboard-page">
        <section class="hero">
          <div class="hero-copy">
            <p class="eyebrow">MULTI-ACCOUNT WORKSPACE</p>
            <h1>All your accounts,<br /><span>one place.</span></h1>
            <p>Create a separate profile for each account, then start or stop sessions from one dashboard without mixing settings.</p>
            <div class="hero-actions">
              <button class="btn btn-primary" id="add-account-button" type="button">${icon('plus')}<span>Add account</span></button>
              <button class="btn btn-secondary" id="start-all-button" type="button">${icon('play')}<span>Start all</span></button>
            </div>
          </div>
          <div class="hero-visual" aria-hidden="true">
            <div class="hero-orbit"></div>
            <div class="hero-core">${icon('logo')}</div>
            <div class="hero-float top">${icon('users')}<span>Isolated profiles</span></div>
            <div class="hero-float bottom">${icon('activity')}<span>Live controls</span></div>
          </div>
        </section>

        <section class="stats-grid" aria-label="Account statistics">
          <article class="stat-card">
            <div class="stat-copy"><div class="stat-label">Total accounts</div><div class="stat-value" id="stat-total">0</div><div class="stat-note">Saved profiles</div></div>
            <div class="stat-icon">${icon('users')}</div>
          </article>
          <article class="stat-card running">
            <div class="stat-copy"><div class="stat-label">Running sessions</div><div class="stat-value" id="stat-running">0</div><div class="stat-note">Active on this device</div></div>
            <div class="stat-icon">${icon('activity')}</div>
          </article>
          <article class="stat-card stopped">
            <div class="stat-copy"><div class="stat-label">Stopped</div><div class="stat-value" id="stat-stopped">0</div><div class="stat-note">Ready to launch</div></div>
            <div class="stat-icon">${icon('stop')}</div>
          </article>
          <article class="stat-card servers">
            <div class="stat-copy"><div class="stat-label">Servers</div><div class="stat-value" id="stat-servers">0</div><div class="stat-note">Unique servers</div></div>
            <div class="stat-icon">${icon('server')}</div>
          </article>
        </section>

        <section class="workspace-grid">
          <section class="panel accounts-panel" id="accounts-panel">
            <div class="panel-heading">
              <div class="panel-title-wrap">
                <span class="panel-title-icon">${icon('users')}</span>
                <div><h2 class="panel-title">My accounts</h2><div class="panel-subtitle">Manage profiles and sessions</div></div>
              </div>
              <div class="panel-tools">
                <div class="search-wrap">${icon('search')}<input class="search-input" id="account-search" type="search" placeholder="Search accounts..." autocomplete="off" /></div>
                <button class="btn btn-quiet" id="panel-add-button" type="button">${icon('plus')}<span>Add</span></button>
              </div>
            </div>
            <div class="filter-bar" role="group" aria-label="Filter accounts">
              <button class="filter-button active" data-filter="all" type="button">All</button>
              <button class="filter-button" data-filter="running" type="button">Running</button>
              <button class="filter-button" data-filter="stopped" type="button">Stopped</button>
            </div>
            <div class="account-list" id="account-list"></div>
          </section>

          <div class="side-stack">
            <section class="panel side-panel">
              <div class="panel-heading">
                <div class="panel-title-wrap"><span class="panel-title-icon">${icon('activity')}</span><div><h2 class="panel-title">Session status</h2><div class="panel-subtitle">Current session summary</div></div></div>
              </div>
              <div class="side-panel-content">
                <div class="active-summary">
                  <div class="summary-label">Active sessions</div>
                  <div class="summary-count-row"><span class="summary-count" id="summary-running">0</span><span class="summary-unit" id="summary-unit">sessions</span></div>
                  <div class="summary-progress"><span id="summary-progress-bar"></span></div>
                  <div class="summary-foot"><span>of all accounts</span><span id="summary-percent">0%</span></div>
                </div>
                <div class="quick-actions">
                  <button class="quick-action" id="quick-start-all" type="button"><span class="quick-icon">${icon('play')}</span><span>Start all accounts</span><span class="chevron">›</span></button>
                  <button class="quick-action" id="quick-stop-all" type="button"><span class="quick-icon">${icon('stop')}</span><span>Stop all sessions</span><span class="chevron">›</span></button>
                  <button class="quick-action" id="quick-settings" type="button"><span class="quick-icon">${icon('settings')}</span><span>Engine settings</span><span class="chevron">›</span></button>
                </div>
              </div>
            </section>
            <div class="notice-card">
              <span class="notice-icon">${icon('info')}</span>
              <div class="notice-text"><strong>A separate profile for every account</strong>Session data and settings are stored locally on your PC. Do not enter your password here; manage login details inside OasisBot.</div>
            </div>
          </div>
        </section>
      </section>

      <section class="page-content settings-page is-hidden" id="settings-page">
        <div class="page-heading">
          <div><h1>Settings</h1><p>Configure the OasisBot engine and review how your data is stored.</p></div>
          <span class="runtime-chip"><span class="tiny-dot"></span><span id="settings-engine-status">Checking engine…</span></span>
        </div>
        <div class="settings-grid">
          <section class="panel settings-card">
            <h2>OasisBot engine</h2>
            <p class="card-desc">In the release build, the engine is bundled into the executable and extracted on first launch. You can also choose an existing copy on your PC.</p>
            <div class="engine-detail">
              <span class="engine-detail-icon">${icon('bolt')}</span>
              <div><strong id="settings-engine-label">Checking…</strong><span id="settings-engine-help">The bundled engine is used unless you choose a custom path.</span></div>
            </div>
            <form id="engine-form">
              <div class="field">
                <label for="engine-path">Path to OasisBot.exe (optional)</label>
                <input class="text-input input-ltr" id="engine-path" name="enginePath" placeholder="C:\\OasisBot\\OasisBot.exe" autocomplete="off" spellcheck="false" />
                <div class="field-hint">Leave this blank to use the bundled engine. A custom executable must be named OasisBot.exe; account and character selection require a build with the included patch.</div>
              </div>
              <div class="settings-actions">
                <button class="btn btn-primary" type="submit">${icon('check')}<span>Save path</span></button>
                <button class="btn btn-secondary" id="clear-engine-path" type="button">Use bundled engine</button>
              </div>
            </form>
            <div class="setting-divider"></div>
            <div class="field-hint">Current engine path</div>
            <div class="engine-path-display" id="current-engine-path">—</div>
          </section>
          <section class="panel settings-card">
            <h2>Privacy & compatibility</h2>
            <p class="card-desc">Oasis Control never stores game passwords. Each entry has its own profile. The optional login name selects an account already saved in OasisBot.</p>
            <ul class="info-list">
              <li><span>Manager data location</span><strong>AppData · local</strong></li>
              <li><span>Concurrent sessions</span><strong>Limited by your PC</strong></li>
              <li><span>Account identifier</span><strong>OasisBot profile name</strong></li>
              <li><span>When the manager closes</span><strong>Started sessions are stopped</strong></li>
            </ul>
            <div class="version-box">OasisBot is a separate open-source project. Review the official repository and license before redistribution. This manager launches a separate engine process for each profile; it does not rewrite the bot itself.</div>
          </section>
        </div>
      </section>
    </main>
  </div>

  <div class="modal-backdrop" id="account-modal" hidden>
    <div class="dialog" role="dialog" aria-modal="true" aria-labelledby="modal-title">
      <div class="dialog-head">
        <div><h2 id="modal-title">Add account</h2><p>Create a separate profile, then start its session from the accounts dashboard.</p></div>
        <button class="dialog-close" id="modal-close" type="button" aria-label="Close">${icon('close')}</button>
      </div>
      <form id="account-form">
        <div class="dialog-body">
          <input id="account-id" type="hidden" />
          <div class="form-grid">
            <div class="field full"><label for="account-label">Display name</label><input class="text-input" id="account-label" name="label" placeholder="e.g. Main account" maxlength="48" required /></div>
            <div class="field full"><label for="account-profile">Profile name</label><input class="text-input input-ltr" id="account-profile" name="profile" placeholder="Main-Character" maxlength="48" pattern="[A-Za-z0-9 _-]+" title="Use English letters, numbers, spaces, - or _" required /><div class="field-hint">Use English letters, numbers, spaces, hyphens, or underscores. Profile names must be unique.</div></div>
            <div class="field"><label for="account-login">OasisBot login name <span class="field-hint">(optional)</span></label><input class="text-input input-ltr" id="account-login" name="loginName" placeholder="Saved login name" maxlength="64" autocomplete="off" /></div>
            <div class="field"><label for="account-character">Character name <span class="field-hint">(optional)</span></label><input class="text-input" id="account-character" name="character" placeholder="Character name" maxlength="48" /></div>
            <div class="field full"><label for="account-server">Server / region <span class="field-hint">(optional)</span></label><input class="text-input" id="account-server" name="server" placeholder="e.g. iSRO · Zeus" maxlength="64" /></div>
            <div class="field full"><label for="account-mode">Launch mode</label><select class="select-input" id="account-mode" name="mode"><option value="client">With game window</option><option value="clientless">Clientless</option></select></div>
          </div>
          <div class="dialog-tip">${icon('info')}<span>Passwords are never stored in Oasis Control. Add your credentials inside OasisBot, then enter the saved login name here to select it during automatic login.</span></div>
        </div>
        <div class="dialog-footer"><button class="btn btn-secondary" id="modal-cancel" type="button">Cancel</button><button class="btn btn-primary" type="submit">${icon('check')}<span id="save-account-label">Save account</span></button></div>
      </form>
    </div>
  </div>
`;

$('#app').innerHTML = appMarkup;
$('#demo-chip').hidden = isDesktop;

function getDemoSnapshot() {
  try {
    const stored = JSON.parse(localStorage.getItem(DEMO_KEY));
    if (stored && Array.isArray(stored.accounts)) {
      return { accounts: stored.accounts, runningIds: stored.runningIds || [], enginePath: stored.enginePath || '' };
    }
  } catch { /* use defaults in a broken local demo cache */ }
  return structuredClone(demoSeed);
}

function saveDemoSnapshot() {
  localStorage.setItem(DEMO_KEY, JSON.stringify({
    accounts: snapshot.accounts,
    runningIds: snapshot.runningIds,
    enginePath: snapshot.enginePath || '',
  }));
}

async function invoke(command, args = {}) {
  if (!isDesktop) throw new Error('Live bot controls are available only in the desktop app.');
  return TAURI_INVOKE(command, args);
}

function showToast(message, type = 'success') {
  const toast = document.createElement('div');
  toast.className = `toast ${type === 'error' ? 'error' : ''}`;
  toast.innerHTML = `${icon(type === 'error' ? 'alert' : 'check')}<span>${escapeHtml(message)}</span>`;
  $('#toast-root').append(toast);
  window.setTimeout(() => toast.remove(), 3600);
}

async function loadSnapshot({ silent = false } = {}) {
  try {
    if (isDesktop) {
      snapshot = await invoke('get_dashboard_state');
    } else {
      const demo = getDemoSnapshot();
      snapshot = {
        ...demo,
        engineReady: true,
        engineLabel: 'OasisBot 2.10.1 · Preview mode',
        demo: true,
      };
    }
    render();
    if (!silent) showToast('Account list refreshed.');
  } catch (error) {
    if (!snapshot.accounts.length) {
      snapshot = { accounts: [], runningIds: [], engineReady: false, engineLabel: 'Unable to read engine status', enginePath: null };
      render();
    }
    if (!silent) showToast(String(error), 'error');
  }
}

function isRunning(accountId) {
  return (snapshot.runningIds || []).includes(accountId);
}

function initials(name) {
  const normalized = String(name || '?').trim();
  return normalized.slice(0, 1).toUpperCase() || '?';
}

function getVisibleAccounts() {
  const query = searchTerm.trim().toLocaleLowerCase();
  return (snapshot.accounts || []).filter((account) => {
    const matchesFilter = activeFilter === 'all' || (activeFilter === 'running' ? isRunning(account.id) : !isRunning(account.id));
    const haystack = [account.label, account.profile, account.loginName, account.character, account.server].join(' ').toLocaleLowerCase();
    return matchesFilter && (!query || haystack.includes(query));
  });
}

function renderAccounts() {
  const list = $('#account-list');
  const accounts = getVisibleAccounts();
  if (!snapshot.accounts.length) {
    list.innerHTML = `<div class="empty-state"><div class="empty-illustration">${icon('usersPlus')}</div><div class="empty-title">No accounts yet</div><div class="empty-copy">Add your first account and assign it a separate profile. Login credentials remain stored inside OasisBot.</div><button class="btn btn-primary" type="button" data-empty-add>${icon('plus')}<span>Add your first account</span></button></div>`;
    return;
  }
  if (!accounts.length) {
    list.innerHTML = `<div class="empty-state"><div class="empty-illustration">${icon('search')}</div><div class="empty-title">No matching results</div><div class="empty-copy">Try another search term or change the status filter.</div></div>`;
    return;
  }
  const header = `<div class="list-header"><span>Account</span><span class="profile-cell">Profile</span><span class="server-cell">Server / character</span><span class="status-cell">Status</span><span></span></div>`;
  const rows = accounts.map((account, index) => {
    const running = isRunning(account.id);
    const button = running
      ? `<button class="row-run stop" data-action="stop" data-id="${escapeHtml(account.id)}" type="button">${icon('stop')} Stop</button>`
      : `<button class="row-run" data-action="start" data-id="${escapeHtml(account.id)}" type="button">${icon('play')} Start</button>`;
    return `<div class="account-row">
      <div class="identity-cell"><div class="account-avatar tone-${index % 4}">${escapeHtml(initials(account.label))}</div><div class="identity-copy"><div class="account-name" title="${escapeHtml(account.label)}">${escapeHtml(account.label)}</div><div class="account-sub">${escapeHtml(account.loginName || 'No login name')}</div></div></div>
      <div class="profile-cell"><span class="profile-tag" title="${escapeHtml(account.profile)}">${escapeHtml(account.profile)}</span></div>
      <div class="server-cell"><div class="server-name">${escapeHtml(account.server || 'No server set')}</div><div class="character-name">${escapeHtml(account.character || 'No character set')}</div></div>
      <div class="status-cell"><span class="status-pill ${running ? 'online' : ''}"><span class="status-dot"></span>${running ? 'Running' : 'Stopped'}</span></div>
      <div class="row-actions"><button class="icon-button" data-action="edit" data-id="${escapeHtml(account.id)}" type="button" title="${running ? 'Stop the session before editing' : 'Edit account'}" aria-label="Edit ${escapeHtml(account.label)}" ${running ? 'disabled' : ''}>${icon('edit')}</button><button class="icon-button delete" data-action="delete" data-id="${escapeHtml(account.id)}" type="button" title="Delete account" aria-label="Delete ${escapeHtml(account.label)}">${icon('trash')}</button>${button}</div>
    </div>`;
  }).join('');
  list.innerHTML = `${header}${rows}`;
}

function renderStats() {
  const accounts = snapshot.accounts || [];
  const running = accounts.filter((account) => isRunning(account.id)).length;
  const servers = new Set(accounts.map((account) => account.server?.trim()).filter(Boolean)).size;
  $('#stat-total').textContent = String(accounts.length);
  $('#stat-running').textContent = String(running);
  $('#stat-stopped').textContent = String(Math.max(0, accounts.length - running));
  $('#stat-servers').textContent = String(servers);
  $('#summary-running').textContent = String(running);
  $('#summary-unit').textContent = running === 1 ? 'session' : 'sessions';
  $('#nav-count').textContent = String(accounts.length);
  const percent = accounts.length ? Math.round((running / accounts.length) * 100) : 0;
  $('#summary-percent').textContent = `${percent}%`;
  $('#summary-progress-bar').style.width = `${percent}%`;
  $('#start-all-button').disabled = !snapshot.engineReady || !accounts.some((account) => !isRunning(account.id));
  $('#quick-start-all').disabled = !snapshot.engineReady || !accounts.some((account) => !isRunning(account.id));
  $('#quick-stop-all').disabled = running === 0;
}

function renderEngine() {
  const ready = Boolean(snapshot.engineReady);
  const engineLabel = snapshot.engineLabel || (ready ? 'OasisBot ready' : 'Engine unavailable');
  $('#engine-title').textContent = engineLabel;
  $('#engine-note').textContent = ready
    ? (snapshot.enginePath ? 'A custom engine path is set.' : 'The engine is ready to launch your profiles.')
    : 'Add an OasisBot.exe path or rebuild with the bundled engine.';
  $('#engine-light').style.background = ready ? 'var(--green)' : 'var(--gold)';
  $('#engine-light').style.boxShadow = ready ? '0 0 11px rgba(135,230,172,.65)' : '0 0 11px rgba(237,201,134,.5)';
  $('#runtime-chip').innerHTML = `<span class="tiny-dot" style="background:${ready ? 'var(--teal)' : 'var(--gold)'}"></span><span>${ready ? 'OasisBot engine' : 'Engine not ready'}</span>`;
  $('#settings-engine-status').textContent = ready ? 'Ready to use' : 'Unavailable';
  $('#settings-engine-label').textContent = engineLabel;
  $('#settings-engine-help').textContent = ready
    ? (snapshot.enginePath ? 'The selected local engine will be used.' : 'The bundled engine will be used.')
    : 'No engine is bundled in development mode. Select a local OasisBot.exe path.';
  $('#engine-path').value = snapshot.enginePath || '';
  $('#current-engine-path').textContent = snapshot.enginePath || (ready ? 'Bundled in the app' : 'Not set');
  $('#start-all-button').title = ready ? '' : 'Engine not ready; open Settings to select OasisBot.exe';
}

function render() {
  renderStats();
  renderAccounts();
  renderEngine();
}

function setPage(page) {
  currentPage = page;
  const dashboard = page === 'dashboard';
  $('#dashboard-page').classList.toggle('is-hidden', !dashboard);
  $('#settings-page').classList.toggle('is-hidden', dashboard);
  document.querySelectorAll('.nav-link').forEach((button) => button.classList.toggle('active', button.dataset.page === page));
  $('#breadcrumb-current').textContent = dashboard ? 'Accounts' : 'Settings';
  $('#topbar-title').textContent = dashboard ? 'Dashboard' : 'App settings';
  if (dashboard) render();
}

function openAccountModal(account = null) {
  const form = $('#account-form');
  form.reset();
  $('#account-id').value = account?.id || '';
  $('#account-label').value = account?.label || '';
  $('#account-profile').value = account?.profile || '';
  $('#account-login').value = account?.loginName || '';
  $('#account-character').value = account?.character || '';
  $('#account-server').value = account?.server || '';
  $('#account-mode').value = account?.mode || 'client';
  $('#modal-title').textContent = account ? 'Edit account' : 'Add account';
  $('#save-account-label').textContent = account ? 'Save changes' : 'Save account';
  $('#account-modal').hidden = false;
  window.setTimeout(() => $('#account-label').focus(), 20);
}

function closeAccountModal() {
  $('#account-modal').hidden = true;
}

async function saveAccount(event) {
  event.preventDefault();
  const input = {
    id: $('#account-id').value || null,
    label: $('#account-label').value.trim(),
    profile: $('#account-profile').value.trim(),
    loginName: $('#account-login').value.trim(),
    character: $('#account-character').value.trim(),
    server: $('#account-server').value.trim(),
    mode: $('#account-mode').value,
  };
  if (!input.label || !input.profile) {
    showToast('Enter a display name and profile name first.', 'error');
    return;
  }
  try {
    if (isDesktop) {
      await invoke('save_account', { input });
    } else {
      const existing = snapshot.accounts.find((item) => item.id === input.id);
      const duplicate = snapshot.accounts.find((item) => item.profile.toLowerCase() === input.profile.toLowerCase() && item.id !== input.id);
      if (duplicate) throw new Error('That profile name is already in use. Choose another name.');
      const account = { ...input, id: input.id || `demo-${crypto.randomUUID()}` };
      snapshot.accounts = existing
        ? snapshot.accounts.map((item) => item.id === input.id ? account : item)
        : [...snapshot.accounts, account];
      saveDemoSnapshot();
    }
    closeAccountModal();
    await loadSnapshot({ silent: true });
    showToast(input.id ? 'Account changes saved.' : 'Account added successfully.');
  } catch (error) {
    showToast(String(error), 'error');
  }
}

async function launchAccount(accountId) {
  if (!snapshot.engineReady) {
    setPage('settings');
    showToast('The OasisBot engine is not ready. Set its path in Settings.', 'error');
    return;
  }
  try {
    if (isDesktop) await invoke('start_account', { accountId });
    else {
      const account = snapshot.accounts.find((item) => item.id === accountId);
      if (snapshot.runningIds.includes(accountId)) return;
      if (snapshot.runningIds.some((id) => snapshot.accounts.find((item) => item.id === id)?.profile.toLowerCase() === account?.profile.toLowerCase())) {
        throw new Error('This profile is already running in another session.');
      }
      snapshot.runningIds.push(accountId);
      saveDemoSnapshot();
    }
    await loadSnapshot({ silent: true });
    const account = snapshot.accounts.find((item) => item.id === accountId);
    showToast(`Launch requested for "${account?.label || 'account'}".`);
  } catch (error) {
    showToast(String(error), 'error');
  }
}

async function stopAccount(accountId) {
  try {
    if (isDesktop) await invoke('stop_account', { accountId });
    else {
      snapshot.runningIds = snapshot.runningIds.filter((id) => id !== accountId);
      saveDemoSnapshot();
    }
    await loadSnapshot({ silent: true });
    showToast('Session stopped.');
  } catch (error) {
    showToast(String(error), 'error');
  }
}

async function startAll() {
  const pending = (snapshot.accounts || []).filter((account) => !isRunning(account.id));
  if (!pending.length) return;
  if (!snapshot.engineReady) {
    setPage('settings');
    showToast('The OasisBot engine is not ready. Set its path in Settings.', 'error');
    return;
  }
  let started = 0;
  const failures = [];
  for (const account of pending) {
    try {
      if (isDesktop) await invoke('start_account', { accountId: account.id });
      else {
        const duplicate = snapshot.runningIds.some((id) => snapshot.accounts.find((item) => item.id === id)?.profile.toLowerCase() === account.profile.toLowerCase());
        if (duplicate) throw new Error('Duplicate profile.');
        snapshot.runningIds.push(account.id);
        saveDemoSnapshot();
      }
      started += 1;
      await wait(180);
    } catch (error) {
      failures.push(`${account.label}: ${String(error)}`);
    }
  }
  await loadSnapshot({ silent: true });
  if (started) showToast(`Launch requested for ${started} account${started === 1 ? '' : 's'}.`);
  if (failures.length) showToast(failures[0], 'error');
}

async function stopAll() {
  const activeCount = (snapshot.runningIds || []).length;
  if (!activeCount) return;
  try {
    if (isDesktop) await invoke('stop_all');
    else {
      snapshot.runningIds = [];
      saveDemoSnapshot();
    }
    await loadSnapshot({ silent: true });
    showToast(`Stopped ${activeCount} session${activeCount === 1 ? '' : 's'}.`);
  } catch (error) {
    showToast(String(error), 'error');
  }
}

async function deleteAccount(accountId) {
  const account = snapshot.accounts.find((item) => item.id === accountId);
  if (!account) return;
  if (!window.confirm(`Remove "${account.label}" from Oasis Control?\nThe profile folder and OasisBot data will not be deleted.`)) return;
  try {
    if (isRunning(accountId)) {
      if (isDesktop) await invoke('stop_account', { accountId });
      else snapshot.runningIds = snapshot.runningIds.filter((id) => id !== accountId);
    }
    if (isDesktop) await invoke('delete_account', { accountId });
    else snapshot.accounts = snapshot.accounts.filter((item) => item.id !== accountId);
    saveDemoSnapshot();
    await loadSnapshot({ silent: true });
    showToast('Account removed from the list.');
  } catch (error) {
    showToast(String(error), 'error');
  }
}

async function saveEnginePath(event) {
  event.preventDefault();
  const path = $('#engine-path').value.trim();
  try {
    if (isDesktop) {
      await invoke('set_engine_path', { path: path || null });
      snapshot = await invoke('get_dashboard_state');
    } else {
      snapshot.enginePath = path || '';
      snapshot.engineLabel = path ? 'Custom local path set' : 'OasisBot 2.10.1 · Preview mode';
      snapshot.engineReady = true;
      saveDemoSnapshot();
    }
    render();
    showToast(path ? 'Engine path saved.' : 'The bundled engine will be used.');
  } catch (error) {
    showToast(String(error), 'error');
  }
}

async function clearEnginePath() {
  try {
    if (isDesktop) {
      await invoke('set_engine_path', { path: null });
      snapshot = await invoke('get_dashboard_state');
    } else {
      snapshot.enginePath = '';
      snapshot.engineLabel = 'OasisBot 2.10.1 · Preview mode';
      snapshot.engineReady = true;
      saveDemoSnapshot();
    }
    render();
    showToast('Switched back to the bundled engine.');
  } catch (error) {
    showToast(String(error), 'error');
  }
}

document.querySelectorAll('.nav-link').forEach((button) => button.addEventListener('click', () => setPage(button.dataset.page)));
$('#settings-shortcut').addEventListener('click', () => setPage('settings'));
$('#quick-settings').addEventListener('click', () => setPage('settings'));
$('#refresh-button').addEventListener('click', () => loadSnapshot());
$('#add-account-button').addEventListener('click', () => openAccountModal());
$('#panel-add-button').addEventListener('click', () => openAccountModal());
$('#start-all-button').addEventListener('click', startAll);
$('#quick-start-all').addEventListener('click', startAll);
$('#quick-stop-all').addEventListener('click', stopAll);
$('#engine-form').addEventListener('submit', saveEnginePath);
$('#clear-engine-path').addEventListener('click', clearEnginePath);
$('#account-form').addEventListener('submit', saveAccount);
$('#modal-close').addEventListener('click', closeAccountModal);
$('#modal-cancel').addEventListener('click', closeAccountModal);
$('#account-modal').addEventListener('click', (event) => { if (event.target === $('#account-modal')) closeAccountModal(); });
$('#account-search').addEventListener('input', (event) => { searchTerm = event.target.value; renderAccounts(); });
document.querySelectorAll('.filter-button').forEach((button) => button.addEventListener('click', () => {
  activeFilter = button.dataset.filter;
  document.querySelectorAll('.filter-button').forEach((item) => item.classList.toggle('active', item === button));
  renderAccounts();
}));
$('#account-list').addEventListener('click', (event) => {
  if (event.target.closest('[data-empty-add]')) { openAccountModal(); return; }
  const button = event.target.closest('[data-action]');
  if (!button) return;
  const { action, id } = button.dataset;
  if (action === 'start') launchAccount(id);
  if (action === 'stop') stopAccount(id);
  if (action === 'edit') openAccountModal(snapshot.accounts.find((account) => account.id === id));
  if (action === 'delete') deleteAccount(id);
});
document.addEventListener('keydown', (event) => { if (event.key === 'Escape' && !$('#account-modal').hidden) closeAccountModal(); });

if (!isDesktop) {
  $('#runtime-chip').title = 'This preview uses demo data. Live bot controls are available in the Tauri desktop app.';
}

async function bootstrap() {
  await loadSnapshot({ silent: true });
  refreshTimer = window.setInterval(() => loadSnapshot({ silent: true }), isDesktop ? 2500 : 5000);
}

bootstrap();
window.addEventListener('beforeunload', () => { if (refreshTimer) window.clearInterval(refreshTimer); });
