import { css, html } from '@umbraco-cms/backoffice/external/lit';
import { UmbLitElement } from '@umbraco-cms/backoffice/lit-element';
import { UMB_AUTH_CONTEXT } from '@umbraco-cms/backoffice/auth';
import { migrationOptions } from './options.mjs';

const fields = {
  typeName: 'Type names', typeDescription: 'Type descriptions', tabs: 'Tabs', groups: 'Groups',
  propertyName: 'Property names', propertyDescription: 'Property descriptions', validation: 'Validation messages'
};

class LocalizationMigrator extends UmbLitElement {
  static properties = {
    inventory: { state: true }, preview: { state: true }, busy: { state: true },
    message: { state: true }, error: { state: true }, policy: { state: true }
  };

  constructor() {
    super();
    this.policy = 'review';
    this.busy = false;
    this.message = '';
    this.error = '';
  }
  #approvedOptions = '';
  #abort;

  disconnectedCallback() {
    this.#abort?.abort();
    super.disconnectedCallback();
  }

  #invalidate() {
    this.preview = null;
    this.#approvedOptions = '';
    this.error = '';
    this.message = '';
  }

  #reset() {
    this.#invalidate();
    this.inventory = null;
    this.policy = 'review';
  }

  async #submit(action) {
    if (this.busy || (action === 'export' && !this.preview?.canExport)) return;
    const root = this.renderRoot;
    const dictionary = root.querySelector('#dictionary').files[0];
    const contentTypes = root.querySelector('#content-types').files[0];
    if (!dictionary || !contentTypes) { this.error = 'Select both uSync ZIPs.'; return; }
    if ([dictionary, contentTypes].some(file => file.size === 0 || file.size > 8 * 1024 * 1024)) {
      this.error = 'Each ZIP must be nonempty and no larger than 8 MiB.';
      return;
    }
    const checked = name => [...root.querySelectorAll(`input[name="${name}"]:checked`)].map(input => input.value);
    const mappings = Object.fromEntries([...root.querySelectorAll('[data-culture]')].map(input => [input.dataset.culture, input.value]));
    const options = action === 'export' ? this.#approvedOptions : JSON.stringify(this.inventory ? migrationOptions(
      checked('files'), checked('fields'), checked('cultures'), mappings, this.policy, root.querySelector('#fallback')?.value
    ) : {});
    const form = new FormData();
    form.set('dictionary', dictionary);
    form.set('contentTypes', contentTypes);
    form.set('options', options);
    if (action === 'export') form.set('fingerprint', this.preview.fingerprint);
    else this.#invalidate();
    this.busy = true;
    this.error = '';
    this.message = action === 'export' ? 'Preparing download...' : 'Reading archives...';
    const request = new AbortController();
    this.#abort = request;
    try {
      const auth = await this.getContext(UMB_AUTH_CONTEXT);
      const token = await auth?.getLatestToken();
      if (!token) throw new Error('Sign in to the backoffice before continuing.');
      const { base } = auth.getOpenApiConfiguration();
      const url = `${(base ?? '').replace(/\/$/, '')}/umbraco/management/api/v1/content-type-localization-migrator/${action}`;
      const response = await fetch(url, {
        method: 'POST', credentials: 'include', headers: { Authorization: `Bearer ${token}` },
        body: form, signal: request.signal, redirect: 'error'
      });
      if (!response.ok) {
        const problem = await response.json().catch(() => null);
        if (response.status === 401) throw new Error('Your session expired. Sign in again.');
        if (response.status === 403) throw new Error('Only Umbraco administrators can run this migration.');
        if (response.status === 409) this.#invalidate();
        throw new Error(problem?.detail || `Request failed (${response.status}).`);
      }
      if (action === 'export') {
        const url = URL.createObjectURL(await response.blob());
        const link = document.createElement('a');
        link.href = url;
        link.download = 'localization-migration.zip';
        link.click();
        setTimeout(() => URL.revokeObjectURL(url), 1000);
        this.message = 'ZIP downloaded. Review its reports before deploying or importing.';
      } else {
        const preview = await response.json();
        this.inventory ??= { files: preview.files, cultures: preview.cultures };
        this.preview = preview;
        this.#approvedOptions = options;
        this.message = preview.canExport ? 'Preview ready to review.' : 'Review blocking issues and preview again.';
        await this.updateComplete;
        this.renderRoot.querySelector('#preview-title')?.focus();
      }
    } catch (error) {
      if (!request.signal.aborted) { this.error = error.message; this.message = ''; }
    } finally { this.busy = false; }
  }

  render() {
    const inventory = this.inventory;
    const preview = this.preview;
    const coverage = new Map(preview?.coverage.map(entry => [`${entry.area}:${entry.key}`, entry.cultures]) ?? []);
    const groups = new Map();
    for (const change of preview?.changes ?? []) {
      if (!groups.has(change.file)) groups.set(change.file, []);
      groups.get(change.file).push(change);
    }
    return html`
      <uui-box headline="Content Type Localization Migrator">
        <p>Reuse legacy dictionary translations. This tool creates a ZIP without changing your site.</p>
        <fieldset ?disabled=${this.busy}>
          <legend>1. Upload uSync exports</legend>
          <div class="grid">
            <label>Dictionary ZIP <input id="dictionary" type="file" accept=".zip,application/zip" @change=${this.#reset}></label>
            <label>ContentTypes ZIP <input id="content-types" type="file" accept=".zip,application/zip" @change=${this.#reset}></label>
          </div>
          <p>ZIP the Dictionary and ContentTypes folders separately. Maximum 8 MiB each.</p>
        </fieldset>
        ${inventory ? html`
          <fieldset ?disabled=${this.busy} @change=${this.#invalidate}>
            <legend>2. Choose what to migrate</legend>
            <details><summary>Content types (${inventory.files.length})</summary>
              <div class="choices">${inventory.files.map(file => html`<label><input type="checkbox" name="files" .value=${file} checked> ${file}</label>`)}</div>
            </details>
            <details><summary>Fields</summary>
              ${Object.entries(fields).map(([field,label]) => html`<label><input type="checkbox" name="fields" .value=${field} checked> ${label}</label>`)}
            </details>
            <details open><summary>Languages and missing translations</summary>
              ${inventory.cultures.map(culture => html`<div class="culture">
                <label><input type="checkbox" name="cultures" .value=${culture} checked> ${culture}</label>
                <label>UI culture override for ${culture} <input data-culture=${culture} placeholder=${culture} @input=${this.#invalidate}></label>
              </div>`)}
              <label>Missing translations <select .value=${this.policy} @change=${event => this.policy = event.target.value}>
                <option value="review">Require review</option><option value="skip">Skip unresolved references</option><option value="fallback">Use selected fallback culture</option>
              </select></label>
              ${this.policy === 'fallback' ? html`<label>Fallback culture <select id="fallback"><option value="">Select a culture</option>${inventory.cultures.map(culture => html`<option value=${culture}>${culture}</option>`)}</select></label>` : ''}
            </details>
          </fieldset>` : ''}
        <button type="button" ?disabled=${this.busy} @click=${() => this.#submit('analyze')}>${inventory ? 'Update preview' : 'Analyze files'}</button>
        <p role="status">${this.message}</p>
        ${this.error ? html`<p role="alert">${this.error}</p>` : ''}
        ${preview ? html`<section aria-labelledby="preview-title">
          <h2 tabindex="-1" id="preview-title">3. Review and download</h2>
          <p>${preview.changes.length} reference changes; ${preview.keyCount} distinct keys; ${preview.unusedCount} unused dictionary keys.</p>
          ${preview.incremental ? html`<p>Existing references are preserved. Merge the partial assets from <code>MergeOnly</code>; do not overwrite existing translations.</p>` : ''}
          ${preview.issues.length ? html`<details open><summary>Issues (${preview.issues.length})</summary><ul>
            ${preview.issues.map(issue => html`<li><strong>${issue.blocking ? 'Blocking' : 'Note'}</strong> ${issue.file} ${issue.field}: ${issue.message}</li>`)}
          </ul></details>` : ''}
          <div class="choices">${[...groups].map(([file, changes]) => html`<details><summary>${file} (${changes.length})</summary>
            <ul>${changes.map(change => html`<li>${fields[change.field] ?? change.field}: <code>${change.oldValue}</code> &rarr; <code>${change.newValue}</code>
              <div>Languages: ${coverage.get(`${change.area}:${change.key}`)?.map(entry =>
                entry.fallback ? `${entry.culture} (fallback from ${entry.fallback})` : entry.culture).join(', ')}</div>
            </li>`)}</ul>
          </details>`)}</div>
          <button type="button" ?disabled=${this.busy || !preview.canExport} @click=${() => this.#submit('export')}>Download migration ZIP</button>
          <p>Deploy to staging and review the uSync diff before importing. Import is manual.</p>
        </section>` : ''}
      </uui-box>`;
  }

  static styles = css`
    :host { display: block; padding: var(--uui-size-layout-1, 24px); }
    uui-box { max-width: 70rem; margin-inline: auto; }
    fieldset { border: 1px solid var(--uui-color-border, #ccc); margin: 0 0 1rem; padding: 1rem; min-inline-size: 0; }
    legend, summary { font-weight: 600; }
    .grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 16rem), 1fr)); gap: 1rem; }
    label { display: block; margin-block: .4rem; overflow-wrap: anywhere; }
    input[type=file] { display: block; margin-top: .5rem; max-width: 100%; }
    .culture { display: flex; flex-wrap: wrap; align-items: baseline; gap: .75rem; }
    details { margin-block: .5rem; overflow-wrap: anywhere; }
    .choices { max-height: 22rem; overflow: auto; }
    button { font: inherit; padding: .5rem .85rem; margin-top: .5rem; }
    :focus-visible { outline: 2px solid currentColor; outline-offset: 3px; }
  `;
}

customElements.define('content-type-localization-migrator', LocalizationMigrator);
export default LocalizationMigrator;
