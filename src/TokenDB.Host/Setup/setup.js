'use strict';
const key = /^#[A-F0-9]{64}$/.test(location.hash) ? location.hash.slice(1) : '';
if (key) history.replaceState(null, '', '/');
const ui = {};
for (const element of document.querySelectorAll('[id]')) ui[element.id] = element;
let databaseTables = [];
let routerUrl = '';
let watcher;

// Memanggil API dengan kunci sesi. Contoh: katalog yang ditolak mengembalikan kode aman.
async function request(path, data) {
  if (!key) throw new Error('Buka kembali URL lengkap dari terminal.');
  const headers = {'X-TokenDB-Setup': key};
  if (data !== undefined) headers['Content-Type'] = 'application/json';
  const response = await fetch(path, {headers, method: data === undefined ? 'GET' : 'POST',
    body: data === undefined ? undefined : JSON.stringify(data)});
  const result = await response.json().catch(() => ({}));
  if (!response.ok) throw new Error(result.code || `HTTP ${response.status}`);
  return result;
}

// Membuat baris kolom tanpa HTML dari input. Contoh: nik memakai TOKENIZE dan grup NIK.
function addColumn(name = '', action = 'REDACT', group = '', filterEnabled = false) {
  const row = document.createElement('div');
  row.className = 'row g-2 align-items-end border rounded bg-body-tertiary pb-2 px-1 mx-0';
  for (const [field, caption, value] of [['name', 'Kolom fisik', name], ['action', 'Aturan', action],
    ['group', 'Grup token', group], ['filter', 'Izinkan filter', filterEnabled]]) {
    const slot = document.createElement('div');
    slot.className = field === 'filter' ? 'col-6 col-lg-2' : 'col-12 col-sm-4 col-lg-3';
    const label = document.createElement('label');
    label.className = field === 'filter' ? 'form-check d-flex align-items-center gap-2 mb-1' : 'form-label d-block mb-0';
    const control = document.createElement(field === 'action' ? 'select' : 'input');
    control.dataset.field = field;
    if (field === 'action') for (const option of ['ALLOW', 'TOKENIZE', 'REDACT', 'DENY']) control.add(new Option(option));
    if (field === 'filter') {
      control.type = 'checkbox'; control.checked = value; control.className = 'form-check-input mt-0';
      label.append(control, caption);
    } else {
      control.value = value;
      control.className = field === 'action' ? 'form-select form-select-sm mt-1' : 'form-control form-control-sm mt-1';
      label.append(caption, control);
    }
    slot.append(label);
    row.append(slot);
  }
  const remove = document.createElement('button');
  remove.textContent = 'Hapus';
  remove.className = 'btn btn-sm btn-outline-danger';
  remove.onclick = () => row.remove();
  const actions = document.createElement('div');
  actions.className = 'col-6 col-lg-1 d-flex justify-content-end';
  actions.append(remove);
  row.append(actions);
  ui.columns.append(row);
}

// Mengubah pilihan database dan aturan kolom menjadi rancangan. Contoh: dbo.employee otomatis memakai ID employee.
function draft() {
  const table = databaseTables[ui.databaseTable.value];
  if (!table) throw new Error('Pilih tabel dari database terlebih dahulu.');
  const columns = [];
  for (const row of ui.columns.children) {
    const [name, action, group, filter] = row.querySelectorAll('[data-field]');
    columns.push({name: name.value.trim(), action: action.value,
      ...(action.value === 'TOKENIZE' ? {group: group.value.trim()} : {}), filterEnabled: filter.checked});
  }
  return {version: 1, policyVersion: 1, sources: [{id: ui.source.value.trim(), provider: ui.provider.value,
    secretReference: ui.secret.value.trim(), tables: [{id: table.id, schema: table.schema, name: table.name, columns}]}]};
}

// Membentuk parameter inventaris dari koneksi saat ini. Contoh: skema kosong berarti semua skema yang terlihat.
function inventoryInput() {
  return {provider: ui.provider.value, source: ui.source.value.trim(), secretReference: ui.secret.value.trim(),
    schema: ui.scanSchema.value.trim() || null};
}

// Membandingkan dua inventaris. Contoh: kolom nik yang berubah dari varchar ke nvarchar dilaporkan.
function inventoryChanges(before, after) {
  const tableKey = c => JSON.stringify([c.schema, c.table]);
  const columnKey = c => JSON.stringify([c.schema, c.table, c.column]);
  const tableLabel = c => `${c.schema}.${c.table}`;
  const oldTables = new Map(before.map(c => [tableKey(c), c]));
  const newTables = new Map(after.map(c => [tableKey(c), c]));
  const oldColumns = new Map(before.map(c => [columnKey(c), c]));
  const newColumns = new Map(after.map(c => [columnKey(c), c]));
  const changes = [];
  for (const [key, c] of newTables) if (!oldTables.has(key)) changes.push(`+ Tabel ${tableLabel(c)}`);
  for (const [key, c] of oldTables) if (!newTables.has(key)) changes.push(`− Tabel ${tableLabel(c)}`);
  for (const [key, c] of newColumns) {
    if (!oldTables.has(tableKey(c))) continue;
    const old = oldColumns.get(key);
    const name = `${tableLabel(c)}.${c.column}`;
    if (!old) changes.push(`+ Kolom ${name}`);
    else if (old.type !== c.type) changes.push(`~ Tipe ${name}: ${old.type} → ${c.type}`);
  }
  for (const [key, c] of oldColumns) if (newTables.has(tableKey(c)) && !newColumns.has(key))
    changes.push(`− Kolom ${tableLabel(c)}.${c.column}`);
  return changes;
}

// Menghentikan jadwal dan mengabaikan hasil lama. Contoh: perubahan koneksi membatalkan pemantauan sebelumnya.
function stopWatch(message = 'Pemantauan dihentikan.') {
  if (!watcher) return;
  clearTimeout(watcher.timer);
  watcher = undefined;
  ui.watchStart.disabled = false;
  ui.watchStop.disabled = true;
  ui.watchMinutes.disabled = false;
  ui.watchStatus.textContent = message;
}

// Memeriksa metadata, lalu menjadwalkan cek berikutnya. Contoh: kegagalan sementara dicoba lagi tanpa mengganti acuan.
async function checkWatch(session) {
  ui.watchStatus.textContent = 'Memeriksa metadata…';
  try {
    const {inventory} = await request('/api/scan', {...session.input, inventoryOnly: true});
    if (watcher !== session) return;
    const evaluated = new Date().toLocaleTimeString();
    const changes = session.previous === undefined ? [] : inventoryChanges(session.previous, inventory);
    ui.watchStatus.textContent = session.previous === undefined ? `Acuan tersimpan (${evaluated}).` :
      `${evaluated}: ${changes.length ? `${changes.length} perubahan terdeteksi.` : 'Tidak ada perubahan.'}`;
    if (changes.length) ui.watchChanges.textContent = `${evaluated}\n${changes.slice(0, 100).join('\n')}` +
      (changes.length > 100 ? `\n… ${changes.length - 100} perubahan lainnya.` : '');
    session.previous = inventory;
  } catch (error) {
    if (watcher === session) ui.watchStatus.textContent = `Cek gagal: ${error.message}. Akan dicoba lagi.`;
  } finally {
    if (watcher === session) session.timer = setTimeout(() => checkWatch(session), session.minutes * 60_000);
  }
}

// Membuat acuan pertama segera. Contoh: interval lima menit memeriksa ulang setelah cek awal selesai.
function startWatch() {
  const minutes = ui.watchMinutes.valueAsNumber;
  if (!Number.isInteger(minutes) || minutes < 1 || minutes > 60) {
    ui.watchStatus.textContent = 'Isi interval 1–60 menit.';
    return;
  }
  watcher = {input: inventoryInput(), minutes};
  ui.watchStart.disabled = ui.watchMinutes.disabled = true;
  ui.watchStop.disabled = false;
  ui.watchChanges.textContent = '';
  checkWatch(watcher);
}

// Memuat daftar database tanpa AI. Contoh: dbo.employee dan ops.employee tampil sebagai dua pilihan.
async function loadTables() {
  const input = inventoryInput();
  ui.loadTables.disabled = true;
  resetTables();
  ui.tableStatus.textContent = 'Memuat tabel dari database…';
  try {
    const response = await request('/api/scan', input);
    if (JSON.stringify(input) !== JSON.stringify(inventoryInput())) return;
    databaseTables = response.source.tables;
    ui.databaseTable.replaceChildren(new Option(databaseTables.length ? 'Pilih tabel/view' : 'Tidak ada tabel yang tersedia', ''));
    databaseTables.forEach((table, i) => ui.databaseTable.add(new Option(`${table.schema}.${table.name}`, i)));
    ui.databaseTable.disabled = databaseTables.length === 0;
    ui.tableStatus.textContent = `${databaseTables.length} tabel/view tersedia.`;
  } catch (error) { ui.tableStatus.textContent = error.message; }
  finally { ui.loadTables.disabled = false; }
}

// Membuang inventaris lama saat koneksi berubah. Contoh: mengganti skema mengharuskan pemuatan ulang.
function resetTables() {
  databaseTables = [];
  ui.databaseTable.replaceChildren(new Option('Muat daftar tabel terlebih dahulu', ''));
  ui.databaseTable.disabled = true;
  ui.tableStatus.textContent = '';
  selectTable();
}

// Mengisi aturan dari kolom tabel terpilih. Contoh: nik muncul sebagai REDACT pada tabel baru.
function selectTable() {
  ui.columns.replaceChildren();
  const table = databaseTables[ui.databaseTable.value];
  ui.test.disabled = ui.addTable.disabled = ui.addColumn.disabled = !table;
  if (!table) return;
  let existing;
  try {
    existing = JSON.parse(ui.catalog.value).sources.find(s => s.id.toLowerCase() === ui.source.value.trim().toLowerCase())
      ?.tables.find(t => t.schema === table.schema && t.name === table.name);
  } catch { /* A draft can be temporarily invalid while it is being edited. */ }
  for (const column of existing?.columns ?? table.columns)
    addColumn(column.name, column.action.toUpperCase(), column.group || '', column.filterEnabled ?? true);
}

// Menjalankan aksi dan menampilkan hasil sebagai teks. Contoh: tes sukses menampilkan daftar metadata.
async function run(action) {
  try { ui.status.textContent = await action(); }
  catch (error) { ui.status.textContent = error.message; }
}

// Memuat versi aktif untuk disunting. Contoh: profil versi 2 disiapkan sebagai draf versi 3.
async function reload() {
  ui.save.disabled = true;
  ui.scan.disabled = true;
  const catalog = await request('/api/catalog');
  catalog.policyVersion++;
  ui.catalog.value = JSON.stringify(catalog, null, 2);
  ui.save.disabled = false;
  ui.scan.disabled = false;
  return 'Profil dimuat.';
}

// Membuat draf untuk satu sumber tanpa menimpa aturan yang sudah ada. Contoh: scan hr menambahkan attendance yang belum terdaftar.
async function scan() {
  const aiProvider = ui.aiProvider.value;
  if (aiProvider && (!ui.aiConsent.checked || !ui.aiModel.value.trim())) {
    ui.scanStatus.textContent = 'Isi ID model dan setujui pengiriman metadata.';
    return;
  }
  ui.scan.disabled = true;
  ui.scanStatus.textContent = 'Memindai metadata…';
  try {
    const result = await request('/api/scan', {...inventoryInput(),
      ...(aiProvider ? {aiProvider, model: ui.aiModel.value.trim(), allowMetadataSharing: true} : {}),
      ...(aiProvider === '9router' && ui.aiUrl.value.trim() ? {aiUrl: ui.aiUrl.value.trim()} : {})});
    const catalog = JSON.parse(ui.catalog.value);
    const source = result.source;
    const existing = catalog.sources.find(s => s.id.toLowerCase() === source.id.toLowerCase());
    let added = source.tables.length;
    if (!existing && added) catalog.sources.push(source);
    if (existing) {
      if (existing.provider !== source.provider || existing.secretReference !== source.secretReference)
        throw new Error('Provider dan variabel koneksi harus sama untuk satu ID sumber.');
      const ids = new Set(existing.tables.map(t => t.id.toLowerCase()));
      const groups = new Set(existing.tables.flatMap(t => t.columns.map(c => c.group)).filter(Boolean));
      let suffix = 0, groupSuffix = 0;
      added = 0;
      for (const table of source.tables) {
        if (existing.tables.some(t => t.schema === table.schema && t.name === table.name)) continue;
        while (ids.has(table.id.toLowerCase())) table.id = `scan_added_${++suffix}`;
        ids.add(table.id.toLowerCase());
        for (const column of table.columns) {
          if (!column.group) continue;
          while (groups.has(column.group)) column.group = `SCAN_MASK_${++groupSuffix}`;
          groups.add(column.group);
        }
        existing.tables.push(table);
        added++;
      }
    }
    ui.catalog.value = JSON.stringify(catalog, null, 2);
    ui.scanStatus.textContent = `${result.scanned} kolom dipindai; ${added} tabel baru masuk draf; ${result.unsupported} nama kolom tidak didukung. Tabel yang sudah dikonfigurasi dipertahankan. Tinjau sebelum menyimpan.`;
  } catch (error) { ui.scanStatus.textContent = error.message; }
  finally { ui.scan.disabled = false; }
}

// Menambahkan atau mengganti tabel dengan ID yang sama. Contoh: hr/employee diubah tanpa menghapus attendance.
function merge() {
  const catalog = JSON.parse(ui.catalog.value);
  const [source] = draft().sources;
  const existing = catalog.sources.find(item => item.id.toLowerCase() === source.id.toLowerCase());
  if (!existing) catalog.sources.push(source);
  else {
    if (existing.provider !== source.provider || existing.secretReference !== source.secretReference)
      throw new Error('Provider dan variabel koneksi harus sama untuk satu ID sumber.');
    const table = source.tables[0];
    const previous = existing.tables.find(item => item.schema === table.schema && item.name === table.name);
    if (previous) table.id = previous.id;
    else {
      const ids = new Set(existing.tables.map(item => item.id.toLowerCase()));
      let suffix = 0;
      while (ids.has(table.id.toLowerCase())) table.id = `scan_added_${++suffix}`;
    }
    existing.tables = existing.tables.filter(item => item !== previous).concat(table);
  }
  ui.catalog.value = JSON.stringify(catalog, null, 2);
  return 'Tabel masuk draf. Klik Simpan profil.';
}

ui.addColumn.onclick = () => addColumn();
ui.loadTables.onclick = loadTables;
ui.databaseTable.onchange = selectTable;
for (const control of [ui.provider, ui.source, ui.secret, ui.scanSchema]) control.oninput = () => {
  resetTables();
  stopWatch('Koneksi berubah. Mulai ulang pemantauan untuk koneksi baru.');
};
ui.watchStart.onclick = startWatch;
ui.watchStop.onclick = () => stopWatch();
ui.scan.onclick = scan;
// Menampilkan endpoint dan petunjuk provider. Contoh: URL 9router dapat diisi dengan port lokal lain.
function updateAiProvider() {
  const provider = ui.aiProvider.value;
  const settings = {
    openai: ['https://api.openai.com/v1/responses', 'Setel OPENAI_API_KEY. Isi ID model yang mendukung Responses API.'],
    claude: ['https://api.anthropic.com/v1/messages', 'Setel ANTHROPIC_API_KEY. Isi ID model Claude dari Anthropic.'],
    google: ['https://generativelanguage.googleapis.com/v1beta/models/', 'Setel GEMINI_API_KEY. Isi ID model Gemini tanpa awalan models/.'],
    '9router': [routerUrl, 'Isi URL lengkap 9router lokal yang berakhir dengan /chat/completions. Kosongkan untuk memakai URL bawaan atau environment. Salin ID model dari 9router.']
  };
  ui.aiModel.disabled = ui.aiConsent.disabled = !ui.aiProvider.value;
  ui.aiConsent.checked = false;
  ui.aiUrl.disabled = !provider;
  ui.aiUrl.readOnly = provider !== '9router';
  ui.aiUrl.value = settings[provider]?.[0] ?? '';
  ui.aiUrl.placeholder = provider === '9router' ? 'http://127.0.0.1:20128/v1/chat/completions' : '';
  ui.aiHint.textContent = settings[provider]?.[1] ?? 'Pilih layanan AI untuk melihat URL dan cara mengisi model.';
}
ui.aiProvider.onchange = updateAiProvider;
ui.aiUrl.oninput = () => { if (ui.aiProvider.value === '9router') routerUrl = ui.aiUrl.value; };
ui.reload.onclick = () => run(reload);
ui.addTable.onclick = () => run(merge);
ui.test.onclick = () => run(async () => JSON.stringify(await request('/api/test', draft()), null, 2));
ui.save.onclick = () => run(async () => {
  await request('/api/catalog', JSON.parse(ui.catalog.value));
  await reload();
  return 'Profil tersimpan. Mulai ulang proses MCP untuk memakai perubahan.';
});
ui.copy.onclick = () => run(async () => {
  ui.mcp.select();
  if (navigator.clipboard) await navigator.clipboard.writeText(ui.mcp.value);
  else return 'Konfigurasi diseleksi. Salin dengan Ctrl+C atau Cmd+C.';
  return 'Konfigurasi disalin.';
});
run(reload);
