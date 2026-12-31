const state = {
  officer: null,
  page: "dashboard",
  lookups: null,
  members: [],
  selectedMemberId: null,
  reportKey: "roster",
  reportQuery: "",
  reportType: "All types",
  reportStatus: "All statuses",
  reportPaid: "All dues",
  tableSort: {},
  navOpen: false
};

const tableRefreshers = {};

const app = document.getElementById("app");

async function api(path, options = {}) {
  const response = await fetch(path, {
    credentials: "include",
    ...options,
    headers: options.body instanceof FormData ? options.headers : { "Content-Type": "application/json", ...(options.headers || {}) }
  });
  if (response.status === 401) {
    state.officer = null;
    render();
    throw new Error("Sign in to continue.");
  }
  const type = response.headers.get("content-type") || "";
  if (type.includes("application/json")) {
    const data = await response.json();
    if (!response.ok) throw new Error(data.error || "The request failed.");
    return data;
  }
  if (!response.ok) throw new Error("The request failed.");
  return response;
}

function money(value) {
  return Number(value || 0).toLocaleString(undefined, { style: "currency", currency: "USD" });
}

function dateLabel(value) {
  if (!value) return "";
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return String(value).slice(0, 10);
  return date.toLocaleDateString(undefined, { month: "short", day: "numeric", year: "numeric" });
}

function dateTimeLabel(value) {
  if (!value) return "";
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return String(value);
  return date.toLocaleString(undefined, { month: "short", day: "numeric", year: "numeric", hour: "numeric", minute: "2-digit" });
}

function isoDate(value) {
  if (!value) return "";
  if (value instanceof Date && !Number.isNaN(value.getTime())) {
    const month = String(value.getMonth() + 1).padStart(2, "0");
    const day = String(value.getDate()).padStart(2, "0");
    return `${value.getFullYear()}-${month}-${day}`;
  }
  return String(value).slice(0, 10);
}

function escapeHtml(value) {
  return String(value ?? "").replace(/[&<>"']/g, ch => ({
    "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;"
  }[ch]));
}

function sponsorMatches(label, query) {
  const text = String(query || "").trim().toLowerCase();
  return !text || String(label || "").toLowerCase().includes(text);
}

function sponsorPickerMarkup() {
  return `
    <div class="sponsor-picker">
      <input type="search" class="sponsor-search" placeholder="Search by name or member number" autocomplete="off" />
      <select name="sponsorId"></select>
    </div>`;
}

function bindSponsorPicker(container, sponsors, selectedId, emptyLabel) {
  const root = container.querySelector(".sponsor-picker");
  if (!root) return;
  const search = root.querySelector(".sponsor-search");
  const select = root.querySelector("select[name=sponsorId]");
  let current = selectedId ? String(selectedId) : "";
  const paint = () => {
    const matches = sponsors.filter(sponsor => sponsorMatches(sponsor.label, search.value));
    if (current && !matches.some(sponsor => String(sponsor.id) === current)) {
      const selected = sponsors.find(sponsor => String(sponsor.id) === current);
      if (selected) matches.unshift(selected);
    }
    select.innerHTML = `<option value="">${escapeHtml(emptyLabel)}</option>` +
      matches.map(sponsor => `<option value="${sponsor.id}" ${String(sponsor.id) === current ? "selected" : ""}>${escapeHtml(sponsor.label)}</option>`).join("");
  };
  search.oninput = paint;
  select.onchange = () => { current = select.value; };
  paint();
}

async function boot() {
  try {
    state.officer = await api("/api/auth/me");
    state.lookups = await api("/api/lookups");
  } catch {
    state.officer = null;
  }
  render();
}

function render() {
  if (!state.officer) {
    renderLogin();
    return;
  }
  if (state.officer.isStaff) {
    renderKiosk();
    return;
  }
  const officer = !state.officer.isCanteenManager;
  const plugins = enabledPlugins();
  const pluginPages = plugins.map(plugin => plugin.webPageId);
  if (state.officer.isCanteenManager && !["activity", ...pluginPages].includes(state.page)) {
    state.page = pluginPages[0] || "activity";
  }
  if (pluginPages.includes(state.page) === false && ["inventory"].includes(state.page)) {
    state.page = officer ? "dashboard" : (pluginPages[0] || "activity");
  }
  app.innerHTML = `
    <div class="shell${state.navOpen ? " nav-open" : ""}">
      <header class="topbar">
        <button type="button" class="menu-btn" id="menuBtn" aria-label="Open menu">Menu</button>
        <div>
          <div class="topbar-post">${escapeHtml(state.officer.postName)}</div>
        </div>
      </header>
      <aside class="nav" id="nav">
        <div class="nav-head">
          <div class="post">${escapeHtml(state.officer.postName)}</div>
          <div class="officer">${escapeHtml(state.officer.displayName)}</div>
        </div>
        ${officer ? navButton("dashboard", "Dashboard") : ""}
        ${officer ? navButton("members", "Members") : ""}
        ${officer ? navButton("reports", "Reports") : ""}
        ${officer ? navButton("import", "Import / Export") : ""}
        ${plugins.map(plugin => navButton(plugin.webPageId, plugin.navLabel)).join("")}
        ${navButton("activity", "Activity")}
        ${officer ? navButton("settings", "Settings") : ""}
        <div class="spacer"></div>
        <button id="signOut">Sign out</button>
        <div class="nav-version">Version ${escapeHtml(state.officer.version || "")}</div>
      </aside>
      <button type="button" class="nav-backdrop" id="navBackdrop" aria-label="Close menu"></button>
      <main class="main" id="page"></main>
    </div>`;
  document.getElementById("signOut").onclick = signOut;
  document.getElementById("menuBtn").onclick = () => setNavOpen(true);
  document.getElementById("navBackdrop").onclick = () => setNavOpen(false);
  document.querySelectorAll("[data-page]").forEach(button => {
    button.onclick = () => { state.page = button.dataset.page; state.navOpen = false; render(); };
  });
  const page = document.getElementById("page");
  if (state.page === "dashboard") renderDashboard(page);
  if (state.page === "members") renderMembers(page);
  if (state.page === "reports") renderReports(page);
  if (state.page === "import") renderImport(page);
  if (pluginPages.includes(state.page) && state.page === "inventory") renderInventory(page);
  if (state.page === "activity") renderActivity(page);
  if (state.page === "settings") renderSettings(page);
}

function fillItemForm(row) {
  const form = document.getElementById("itemForm");
  form.id.value = row.id;
  form.sku.value = row.sku;
  form.name.value = row.name;
  form.category.value = row.category;
  form.unit.value = row.unit;
  form.onHand.value = row.onHand;
  form.parLevel.value = row.parLevel;
  form.reorderPoint.value = row.reorderPoint;
  form.unitCost.value = row.unitCost;
  form.vendorId.value = row.vendorId || "";
}

function enabledPlugins() {
  return (state.officer?.plugins || []).filter(plugin => plugin.enabled);
}

function navButton(id, label) {
  return `<button data-page="${id}" class="${state.page === id ? "active" : ""}">${label}</button>`;
}

function setNavOpen(open) {
  state.navOpen = open;
  document.querySelector(".shell")?.classList.toggle("nav-open", open);
}

function renderLogin() {
  app.innerHTML = `
    <div class="login-wrap">
      <form class="login-card" id="loginForm">
        <div class="brand">VFW POST</div>
        <h1>Post Manager</h1>
        <label>Username</label>
        <input name="username" autocomplete="username" required />
        <label>Password</label>
        <input name="password" type="password" autocomplete="current-password" required />
        <p class="error" id="loginError"></p>
        <button class="primary" type="submit">Sign in</button>
      </form>
    </div>`;
  document.getElementById("loginForm").onsubmit = async event => {
    event.preventDefault();
    const form = new FormData(event.target);
    try {
      state.officer = await api("/api/auth/login", {
        method: "POST",
        body: JSON.stringify({ username: form.get("username"), password: form.get("password") })
      });
      state.lookups = await api("/api/lookups");
      const pluginPage = enabledPlugins()[0]?.webPageId;
      state.page = state.officer.isCanteenManager
        ? (pluginPage || "activity")
        : "dashboard";
      render();
    } catch (error) {
      document.getElementById("loginError").textContent = error.message;
    }
  };
}

async function signOut() {
  await api("/api/auth/logout", { method: "POST", body: "{}" });
  state.officer = null;
  render();
}

async function renderDashboard(page) {
  page.innerHTML = `<p class="muted">Loading dashboard...</p>`;
  const data = await api("/api/dashboard");
  page.innerHTML = `
    <div class="toolbar">
      <div>
        <h1>Dashboard</h1>
      </div>
      <button class="secondary" id="refreshDash">Refresh</button>
    </div>
    ${data.ratesUnset ? `<div class="card" style="background:#FFF6E4;margin-bottom:12px">Set the annual dues amounts in Settings before recording payments.</div>` : ""}
    <div class="stats">
      ${stat("Active", data.activeCount)}
      ${stat("Lapsed", data.lapsedCount)}
      ${stat("Unpaid", data.unpaidCount)}
      ${stat("Expiring in 30 days", data.expiring30Count)}
      ${stat("Expiring in 60 days", data.expiring60Count)}
      ${stat("New memberships paid", data.newMembershipCount)}
      ${stat("This year", money(data.newMembershipRevenueThisYear))}
    </div>
    <div class="card" style="margin-bottom:12px">
      <h2>Counts by type</h2>
      <div id="dashTypeTable"></div>
    </div>
    <div class="grid-2">
      <div class="card">
        <h2>Lapsed members</h2>
        <div class="dash-list" id="dashLapsed"></div>
      </div>
      <div class="card">
        <h2>Expiring within 60 days</h2>
        <div class="dash-list" id="dashExpiring"></div>
      </div>
    </div>`;
  const paintDashTables = () => {
    document.getElementById("dashTypeTable").innerHTML = table(
      ["Type", "Active", "Lapsed", "Deceased", "Transferred", "Total"],
      data.byType.map(row => [row.typeName, row.active, row.lapsed, row.deceased, row.transferred, row.total]),
      "",
      "dash-types");
    document.getElementById("dashLapsed").innerHTML = memberMiniTable(data.lapsed, "Expired", "dash-lapsed");
    document.getElementById("dashExpiring").innerHTML = memberMiniTable(data.expiring, "Expires", "dash-expiring");
    bindSortableTables(page);
  };
  tableRefreshers["dash-types"] = paintDashTables;
  tableRefreshers["dash-lapsed"] = paintDashTables;
  tableRefreshers["dash-expiring"] = paintDashTables;
  document.getElementById("refreshDash").onclick = () => renderDashboard(page);
  paintDashTables();
}

function stat(label, value) {
  return `<div class="card stat"><label>${label}</label><div class="value">${escapeHtml(value)}</div></div>`;
}

function memberMiniTable(rows, dateHeader, sortId) {
  return table(["First name", "Last name", "Type", dateHeader], (rows || []).map(row => [row.firstName, row.lastName, row.membershipTypeName, row.periodEndLabel]), "", sortId);
}

async function renderMembers(page) {
  page.innerHTML = `
    <h1>Members</h1>
    <div class="toolbar members-toolbar">
      <div class="member-filters">
        <input id="memberSearch" placeholder="Search" />
        <select id="typeFilter"><option>All types</option>${state.lookups.types.map(t => `<option>${t.label}</option>`).join("")}</select>
        <select id="statusFilter"><option>All statuses</option>${state.lookups.statuses.map(t => `<option>${t.label}</option>`).join("")}</select>
        <select id="paidFilter"><option>All dues</option><option>Paid</option><option>Unpaid</option></select>
      </div>
      <div class="actions">
        <button class="primary" id="addMember">Add member</button>
        <button class="secondary" id="editMember">Edit</button>
        <button class="secondary" id="payMember">Record payment</button>
        <button class="danger" id="deleteMember">Delete</button>
      </div>
    </div>
    <div class="table-wrap" id="memberTable"></div>
    <p class="subtitle" id="memberStatus"></p>`;
  const reload = async () => {
    const params = new URLSearchParams({
      q: document.getElementById("memberSearch").value,
      type: document.getElementById("typeFilter").value,
      status: document.getElementById("statusFilter").value,
      paid: document.getElementById("paidFilter").value
    });
    state.members = await api("/api/members?" + params.toString());
    paintMembers();
  };
  const paintMembers = () => {
    document.getElementById("memberTable").innerHTML = membersTable(state.members);
    document.getElementById("memberStatus").textContent = state.members.length
      ? `${state.members.length} member(s)`
      : "No members match this search. Add a member from your paper records.";
    bindMemberRows();
    bindSortableTables(page);
  };
  tableRefreshers.members = paintMembers;
  ["memberSearch", "typeFilter", "statusFilter", "paidFilter"].forEach(id => {
    document.getElementById(id).oninput = reload;
    document.getElementById(id).onchange = reload;
  });
  document.getElementById("addMember").onclick = () => openMemberEditor().catch(error => alert(error.message));
  document.getElementById("editMember").onclick = () => withSelected(id => openMemberEditor(id).catch(error => alert(error.message)));
  document.getElementById("payMember").onclick = () => withSelected(id => openPayment(id).catch(error => alert(error.message)));
  document.getElementById("deleteMember").onclick = deleteSelected;
  await reload();
}

function membersTable(rows) {
  const columns = [
    { header: "Number", value: row => row.localMemberNumber },
    { header: "First name", value: row => row.firstName },
    { header: "Last name", value: row => row.lastName },
    { header: "Type", value: row => row.typeName },
    { header: "Status", value: row => row.statusName },
    { header: "Dues", value: row => row.paidLabel },
    { header: "Period", value: row => row.periodStart },
    { header: "Phone", value: row => row.phone },
    { header: "Email", value: row => row.email },
    { header: "Sponsor", value: row => row.sponsorName },
    { header: "Application", value: row => row.applicationLabel }
  ];
  const ordered = sortedRows(rows, state.tableSort.members, (row, column) => columns[column].value(row));
  const body = ordered.map(row => `
    <tr data-id="${row.id}" class="${state.selectedMemberId === row.id ? "selected" : ""}">
      <td>${escapeHtml(row.localMemberNumber)}</td>
      <td>${escapeHtml(row.firstName)}</td>
      <td>${escapeHtml(row.lastName)}</td>
      <td>${escapeHtml(row.typeName)}</td>
      <td>${escapeHtml(row.statusName)}</td>
      <td>${escapeHtml(row.paidLabel)}</td>
      <td>${escapeHtml(row.periodLabel)}</td>
      <td>${escapeHtml(row.phone)}</td>
      <td>${escapeHtml(row.email)}</td>
      <td>${escapeHtml(row.sponsorName)}</td>
      <td>${escapeHtml(row.applicationLabel)}</td>
    </tr>`).join("");
  return `<table data-sort-id="members"><thead><tr>${headerCells(columns.map(column => column.header), "members")}</tr></thead><tbody>${body}</tbody></table>`;
}

function bindMemberRows() {
  document.querySelectorAll("#memberTable tbody tr").forEach(row => {
    row.onclick = () => {
      state.selectedMemberId = Number(row.dataset.id);
      bindMemberRows();
      document.querySelectorAll("#memberTable tbody tr").forEach(item => item.classList.toggle("selected", Number(item.dataset.id) === state.selectedMemberId));
    };
    row.ondblclick = () => openMemberEditor(Number(row.dataset.id)).catch(error => alert(error.message));
  });
}

function withSelected(action) {
  if (!state.selectedMemberId) {
    alert("Select a member first.");
    return;
  }
  action(state.selectedMemberId);
}

async function deleteSelected() {
  if (!state.selectedMemberId) {
    alert("Select a member first.");
    return;
  }
  if (!confirm("Delete this member and their application files?")) return;
  await api("/api/members/" + state.selectedMemberId, { method: "DELETE" });
  state.selectedMemberId = null;
  render();
}

async function openMemberEditor(id) {
  const member = id ? await api("/api/members/" + id) : null;
  const sponsorParams = new URLSearchParams();
  if (id) sponsorParams.set("excludeId", String(id));
  if (member?.sponsorId) sponsorParams.set("includeId", String(member.sponsorId));
  const sponsors = await api("/api/members/sponsors" + (sponsorParams.toString() ? "?" + sponsorParams.toString() : ""));
  const quote = await api("/api/payments/quote-new?" + new URLSearchParams({ type: member?.type || "VfwPost", date: isoDate(member?.joinDate) || isoDate(new Date()), life: member?.isLifeMember || false }));
  showModal(`
    <h1>${id ? "Edit member" : "Add member"}</h1>
    <p class="subtitle">${escapeHtml(member?.localMemberNumber || "Assigned on save")}</p>
    <form id="memberForm">
      <div class="grid-2">
        <div>
          ${field("First name", "firstName", member?.firstName)}
          ${field("Last name", "lastName", member?.lastName)}
          <label>Membership type</label>
          <select name="type">${state.lookups.types.map(t => `<option value="${t.value}" ${member?.type === t.value ? "selected" : ""}>${t.label}</option>`).join("")}</select>
          <label class="check"><input type="checkbox" name="isLifeMember" ${member?.isLifeMember ? "checked" : ""} /> Life member</label>
          <label>Status</label>
          <select name="status">${state.lookups.statuses.map(t => `<option value="${t.value}" ${(!member && t.value === "Active") || member?.status === t.value ? "selected" : ""}>${t.label}</option>`).join("")}</select>
          ${field("Join date", "joinDate", isoDate(member?.joinDate) || isoDate(new Date()), "date")}
          ${field("Period start", "periodStart", isoDate(member?.periodStart) || isoDate(quote.periodStart), "date")}
          ${field("Period end", "periodEnd", isoDate(member?.periodEnd) || isoDate(quote.periodEnd), "date")}
          <p class="muted" id="duesHint">${escapeHtml(quote.summary || "")}</p>
        </div>
        <div>
          ${field("National member number", "nationalMemberNumber", member?.nationalMemberNumber)}
          ${field("Street address", "streetAddress", member?.streetAddress)}
          ${field("City", "city", member?.city)}
          <div class="grid-2">
            ${field("State", "state", member?.state)}
            ${field("ZIP", "postalCode", member?.postalCode)}
          </div>
          ${field("Phone", "phone", member?.phone)}
          ${field("Email", "email", member?.email)}
          ${field("Date of birth", "dateOfBirth", isoDate(member?.dateOfBirth), "date")}
          ${field("Branch of service", "branchOfService", member?.branchOfService)}
          <label class="check"><input type="checkbox" name="isGrandfathered" ${member?.isGrandfathered ? "checked" : ""} /> Grandfathered</label>
          <label>Sponsor</label>
          ${sponsorPickerMarkup()}
          <label>Notes</label>
          <textarea name="notes">${escapeHtml(member?.notes || "")}</textarea>
        </div>
      </div>
      ${id ? applicationBlock(member) : `
        <div class="card">
          <label class="check"><input type="checkbox" name="recordOpeningPayment" /> Record dues payment for this period</label>
          ${field("Amount", "openingAmount", Number(quote.amount || 0).toFixed(2))}
          <label>Method</label>
          <select name="openingMethod">${state.lookups.methods.map(m => `<option value="${m.value}">${m.label}</option>`).join("")}</select>
        </div>`}
      <p class="error" id="memberError"></p>
      <div class="actions" style="justify-content:flex-end">
        <button type="button" class="secondary" id="cancelModal">Cancel</button>
        <button class="primary" type="submit">Save</button>
      </div>
    </form>`);
  document.getElementById("cancelModal").onclick = closeModal;
  bindSponsorPicker(document.getElementById("memberForm"), sponsors, member?.sponsorId, "None");
  bindContactInputs(document.getElementById("memberForm"));
  document.getElementById("memberForm").onsubmit = async event => {
    event.preventDefault();
    const form = event.target;
    const payload = {
      firstName: form.firstName.value,
      lastName: form.lastName.value,
      type: form.type.value,
      status: form.status.value,
      joinDate: form.joinDate.value,
      periodStart: form.periodStart.value,
      periodEnd: form.periodEnd.value,
      nationalMemberNumber: form.nationalMemberNumber.value,
      streetAddress: form.streetAddress.value,
      city: form.city.value,
      state: form.state.value,
      postalCode: form.postalCode.value,
      phone: form.phone.value,
      email: form.email.value,
      dateOfBirth: form.dateOfBirth.value || null,
      branchOfService: form.branchOfService.value,
      sponsorId: form.sponsorId.value ? Number(form.sponsorId.value) : null,
      isLifeMember: form.isLifeMember.checked,
      isGrandfathered: form.isGrandfathered.checked,
      notes: form.notes.value,
      recordOpeningPayment: form.recordOpeningPayment ? form.recordOpeningPayment.checked : false,
      openingAmount: form.openingAmount ? Number(form.openingAmount.value) : 0,
      openingMethod: form.openingMethod ? form.openingMethod.value : "Cash"
    };
    try {
      const saved = await api(id ? "/api/members/" + id : "/api/members", {
        method: id ? "PUT" : "POST",
        body: JSON.stringify(payload)
      });
      closeModal();
      state.selectedMemberId = saved.id;
      if (!id) await openMemberEditor(saved.id);
      else render();
    } catch (error) {
      document.getElementById("memberError").textContent = error.message;
    }
  };
  if (id) {
    bindApplications(id);
    paintPaymentHistory(member);
  }
}

function paintPaymentHistory(member) {
  const host = document.getElementById("paymentHistory");
  if (!host) return;
  const rows = (member.payments || []).map(p => [dateLabel(p.paymentDate), money(p.amount), p.methodName, `${dateLabel(p.periodStart)} – ${dateLabel(p.periodEnd)}`, p.notes || ""]);
  tableRefreshers.payments = () => paintPaymentHistory(member);
  host.innerHTML = table(["Date", "Amount", "Method", "Period", "Notes"], rows, "wrap-cells", "payments");
  bindSortableTables(document.getElementById("modal"));
}

function applicationBlock(member) {
  const files = (member.applications || []).map(file => `<div><a href="/api/members/${member.id}/applications/${file.id}" target="_blank">${escapeHtml(file.originalFileName)}</a> <button type="button" class="danger" data-remove="${file.id}">Remove</button></div>`).join("") || "<p class='muted'>No application files yet.</p>";
  const payments = (member.payments || []).length
    ? `<div id="paymentHistory"></div>`
    : `<p class="muted">No payments recorded.</p>`;
  return `
    <div class="card" style="margin:12px 0">
      <h2>Application</h2>
      <div id="applicationList">${files}</div>
      <input type="file" id="applicationFile" multiple accept=".pdf,.jpg,.jpeg,.png,.gif,.bmp,.tif,.tiff,.webp,.heic,.heif" />
      <button type="button" class="primary" id="uploadApplication">Attach application</button>
    </div>
    <div class="card"><h2>Payment history</h2>${payments}</div>`;
}

function bindApplications(id) {
  document.getElementById("uploadApplication").onclick = async () => {
    const input = document.getElementById("applicationFile");
    if (!input.files.length) return;
    const data = new FormData();
    [...input.files].forEach(file => data.append("files", file));
    try {
      await api("/api/members/" + id + "/applications", { method: "POST", body: data });
      closeModal();
      openMemberEditor(id);
    } catch (error) {
      document.getElementById("memberError").textContent = error.message;
    }
  };
  document.querySelectorAll("[data-remove]").forEach(button => {
    button.onclick = async () => {
      await api(`/api/members/${id}/applications/${button.dataset.remove}`, { method: "DELETE" });
      closeModal();
      openMemberEditor(id);
    };
  });
}

async function openPayment(id) {
  const member = await api("/api/members/" + id);
  const quote = await api(`/api/members/${id}/quote?date=${isoDate(new Date())}`);
  showModal(`
    <h1>Record payment</h1>
    <p class="subtitle">${escapeHtml(member.localMemberNumber)} — ${escapeHtml(member.firstName)} ${escapeHtml(member.lastName)}</p>
    <form id="paymentForm">
      ${field("Payment date", "paymentDate", isoDate(new Date()), "date")}
      ${field("Amount", "amount", Number(quote.amount || 0).toFixed(2))}
      <p class="muted">${escapeHtml(quote.summary || "")}</p>
      <label>Method</label>
      <select name="method">${state.lookups.methods.map(m => `<option value="${m.value}">${m.label}</option>`).join("")}</select>
      ${field("Period start", "periodStart", isoDate(quote.periodStart), "date")}
      ${field("Period end", "periodEnd", isoDate(quote.periodEnd), "date")}
      <label>Notes</label>
      <textarea name="notes"></textarea>
      <p class="error" id="paymentError"></p>
      <div class="actions" style="justify-content:flex-end">
        <button type="button" class="secondary" id="cancelModal">Cancel</button>
        <button class="primary" type="submit">Save</button>
      </div>
    </form>`);
  document.getElementById("cancelModal").onclick = closeModal;
  document.getElementById("paymentForm").onsubmit = async event => {
    event.preventDefault();
    const form = event.target;
    try {
      await api(`/api/members/${id}/payments`, {
        method: "POST",
        body: JSON.stringify({
          paymentDate: form.paymentDate.value,
          amount: Number(form.amount.value),
          method: form.method.value,
          periodStart: form.periodStart.value,
          periodEnd: form.periodEnd.value,
          notes: form.notes.value
        })
      });
      closeModal();
      render();
    } catch (error) {
      document.getElementById("paymentError").textContent = error.message;
    }
  };
}

function reportQueryString(format) {
  const params = new URLSearchParams();
  if (format) params.set("format", format);
  if (state.reportQuery) params.set("q", state.reportQuery);
  if (state.reportType && state.reportType !== "All types") params.set("type", state.reportType);
  if (state.reportStatus && state.reportStatus !== "All statuses") params.set("status", state.reportStatus);
  if (state.reportPaid && state.reportPaid !== "All dues") params.set("paid", state.reportPaid);
  const query = params.toString();
  return query ? `?${query}` : "";
}

async function renderInventory(page, selectedItemId) {
  page.innerHTML = `<p class="muted">Loading inventory...</p>`;
  const [items, vendors, orders] = await Promise.all([
    api("/api/inventory/items"),
    api("/api/inventory/vendors"),
    api("/api/inventory/orders")
  ]);
  const categories = state.lookups.inventoryCategories || [];
  const units = state.lookups.inventoryUnits || [];
  page.innerHTML = `
    <h1>Inventory</h1>
    <p class="subtitle">Track bar and kitchen stock, import daily counts or sales, and build vendor order lists.</p>
    <div class="toolbar">
      <div class="actions">
        <button class="primary" id="importInventory">Import daily update</button>
        <button class="secondary" id="exportInventory">Export stock</button>
        <button class="secondary" id="inventoryTemplate">Download template</button>
        <button class="secondary" id="buildOrders">Build order list</button>
        <button class="secondary" id="exportOrders">Export order list</button>
      </div>
    </div>
    <p class="error" id="inventoryError"></p>
    <p class="ok" id="inventoryStatus"></p>
    <div class="card" style="margin-bottom:12px">
      <h2>Stock</h2>
      <div class="toolbar">
        <input class="grow" id="inventorySearch" placeholder="Search" />
        <select id="inventoryCategory"><option>All categories</option>${categories.map(c => `<option value="${c.value}">${c.label}</option>`).join("")}</select>
        <label class="check"><input type="checkbox" id="lowStockOnly" /> Low stock only</label>
      </div>
      <div id="inventoryTable"></div>
    </div>
    <form class="card" id="itemForm" style="margin-bottom:12px">
      <h2>Item</h2>
      <input type="hidden" name="id" value="0" />
      <div class="grid-4">
        ${field("SKU", "sku", "")}
        ${field("Name", "name", "")}
        <div><label>Category</label><select name="category">${categories.map(c => `<option value="${c.value}">${c.label}</option>`).join("")}</select></div>
        <div><label>Unit</label><select name="unit">${units.map(u => `<option value="${u.value}">${u.label}</option>`).join("")}</select></div>
        ${field("On hand", "onHand", "0")}
        ${field("Par level", "parLevel", "0")}
        ${field("Reorder point", "reorderPoint", "0")}
        ${field("Unit cost", "unitCost", "0")}
        <div><label>Vendor</label><select name="vendorId"><option value="">None</option>${vendors.map(v => `<option value="${v.id}">${escapeHtml(v.name)}</option>`).join("")}</select></div>
      </div>
      <button class="primary" type="submit">Save item</button>
    </form>
    <form class="card" id="vendorForm" style="margin-bottom:12px">
      <h2>Vendors</h2>
      <div id="vendorTable"></div>
      <div class="grid-4" style="margin-top:12px">
        ${field("Name", "name", "")}
        ${field("Contact", "contactName", "")}
        ${field("Phone", "phone", "")}
        ${field("Email", "email", "")}
        ${field("Typical order day", "typicalOrderDay", "")}
      </div>
      <button class="primary" type="submit">Save vendor</button>
    </form>
    <div class="card">
      <h2>Orders</h2>
      ${orders.map(order => `
        <div class="card" style="margin-bottom:8px">
          <strong>${escapeHtml(order.vendorName)}</strong> · ${escapeHtml(order.status)}
          <div class="actions" style="margin:8px 0">
            ${order.status === "Draft" ? `<button class="secondary" data-ordered="${order.id}">Mark ordered</button>` : ""}
            ${order.status === "Ordered" ? `<button class="primary" data-received="${order.id}">Mark received</button>` : ""}
          </div>
          ${(order.lines || []).map(line => `
            <div class="row">
              <span>${escapeHtml(line.sku)} ${escapeHtml(line.name)} · suggested ${line.suggestedQty}</span>
              <input data-line="${line.id}" value="${line.orderQty}" ${order.status === "Draft" ? "" : "disabled"} style="width:80px" />
              ${order.status === "Draft" ? `<button class="secondary" data-save-line="${line.id}">Save qty</button>` : ""}
            </div>`).join("")}
        </div>`).join("") || `<p class="muted">No orders yet.</p>`}
    </div>`;

  bindContactInputs(document.getElementById("vendorForm"));
  const reloadItems = async () => {
    const params = new URLSearchParams({
      q: document.getElementById("inventorySearch").value,
      category: document.getElementById("inventoryCategory").value,
      lowStock: document.getElementById("lowStockOnly").checked
    });
    const rows = await api("/api/inventory/items?" + params.toString());
    paintInventoryItems(rows, selectedItemId);
  };
  const paintVendors = () => {
    document.getElementById("vendorTable").innerHTML = table(
      ["Name", "Contact", "Phone", "Email", "Order day"],
      vendors.map(v => [v.name, v.contactName, v.phone, v.email, v.typicalOrderDay]),
      "",
      "vendors");
    bindSortableTables(page);
  };
  tableRefreshers.vendors = paintVendors;
  paintVendors();
  await reloadItems();
  ["inventorySearch", "inventoryCategory", "lowStockOnly"].forEach(id => {
    document.getElementById(id).oninput = reloadItems;
    document.getElementById(id).onchange = reloadItems;
  });
  document.getElementById("exportInventory").onclick = () => download("/api/inventory/export?format=csv");
  document.getElementById("inventoryTemplate").onclick = () => download("/api/inventory/template?format=csv");
  document.getElementById("exportOrders").onclick = () => download("/api/inventory/orders/export?format=csv");
  document.getElementById("importInventory").onclick = () => {
    const input = document.createElement("input");
    input.type = "file";
    input.accept = ".csv,.xlsx";
    input.onchange = async () => {
      if (!input.files[0]) return;
      const body = new FormData();
      body.append("file", input.files[0]);
      try {
        const result = await api("/api/inventory/import", { method: "POST", body });
        document.getElementById("inventoryStatus").textContent = result.summary;
        document.getElementById("inventoryError").textContent = (result.errors || []).join(" ");
        renderInventory(page);
      } catch (error) {
        document.getElementById("inventoryError").textContent = error.message;
      }
    };
    input.click();
  };
  document.getElementById("buildOrders").onclick = async () => {
    try {
      await api("/api/inventory/orders", { method: "POST", body: "{}" });
      renderInventory(page);
    } catch (error) {
      document.getElementById("inventoryError").textContent = error.message;
    }
  };
  document.getElementById("itemForm").onsubmit = async event => {
    event.preventDefault();
    const form = event.target;
    try {
      const saved = await api("/api/inventory/items", {
        method: "POST",
        body: JSON.stringify({
          id: Number(form.id.value || 0),
          sku: form.sku.value,
          name: form.name.value,
          category: form.category.value,
          unit: form.unit.value,
          onHand: Number(form.onHand.value),
          parLevel: Number(form.parLevel.value),
          reorderPoint: Number(form.reorderPoint.value),
          unitCost: Number(form.unitCost.value),
          vendorId: form.vendorId.value ? Number(form.vendorId.value) : null
        })
      });
      renderInventory(page, saved.id);
    } catch (error) {
      document.getElementById("inventoryError").textContent = error.message;
    }
  };
  document.getElementById("vendorForm").onsubmit = async event => {
    event.preventDefault();
    const form = event.target;
    try {
      await api("/api/inventory/vendors", {
        method: "POST",
        body: JSON.stringify({
          id: 0,
          name: form.name.value,
          contactName: form.contactName.value,
          phone: form.phone.value,
          email: form.email.value,
          typicalOrderDay: form.typicalOrderDay.value
        })
      });
      renderInventory(page);
    } catch (error) {
      document.getElementById("inventoryError").textContent = error.message;
    }
  };
  page.querySelectorAll("[data-save-line]").forEach(button => {
    button.onclick = async () => {
      const id = button.dataset.saveLine;
      const qty = page.querySelector(`[data-line="${id}"]`).value;
      try {
        await api(`/api/inventory/order-lines/${id}`, { method: "PUT", body: JSON.stringify({ orderQty: Number(qty) }) });
        renderInventory(page);
      } catch (error) {
        document.getElementById("inventoryError").textContent = error.message;
      }
    };
  });
  page.querySelectorAll("[data-ordered]").forEach(button => {
    button.onclick = async () => {
      try {
        await api(`/api/inventory/orders/${button.dataset.ordered}/ordered`, { method: "POST", body: "{}" });
        renderInventory(page);
      } catch (error) {
        document.getElementById("inventoryError").textContent = error.message;
      }
    };
  });
  page.querySelectorAll("[data-received]").forEach(button => {
    button.onclick = async () => {
      try {
        await api(`/api/inventory/orders/${button.dataset.received}/received`, { method: "POST", body: "{}" });
        renderInventory(page);
      } catch (error) {
        document.getElementById("inventoryError").textContent = error.message;
      }
    };
  });
}

async function renderActivity(page) {
  page.innerHTML = `<p class="muted">Loading activity...</p>`;
  const rows = await api("/api/activity");
  page.innerHTML = `
    <div class="toolbar">
      <div>
        <h1>Activity</h1>
        <p class="subtitle">${state.officer.isCanteenManager ? "Who changed inventory records." : "Who signed in and who changed records."}</p>
      </div>
      <button class="secondary" id="refreshActivity">Refresh</button>
    </div>
    <div class="toolbar">
      <input class="grow" id="activitySearch" placeholder="Search activity" />
    </div>
    <div id="activityTable"></div>
    <p class="subtitle" id="activityStatus"></p>`;
  const draw = () => {
    const query = document.getElementById("activitySearch").value.trim().toLowerCase();
    const filtered = rows.filter(row => {
      if (!query) return true;
      return [dateTimeLabel(row.occurredAt), row.displayName, row.username, row.action, row.details]
        .some(value => String(value || "").toLowerCase().includes(query));
    });
    document.getElementById("activityTable").innerHTML = table(
      ["When", "Who", "Username", "Action", "Details"],
      filtered.map(row => [dateTimeLabel(row.occurredAt), row.displayName, row.username, row.action, row.details]),
      "wrap-cells",
      "activity");
    document.getElementById("activityStatus").textContent =
      filtered.length === 1 ? "1 activity record." : `${filtered.length} activity records.`;
    bindSortableTables(page);
  };
  tableRefreshers.activity = draw;
  document.getElementById("refreshActivity").onclick = () => renderActivity(page);
  document.getElementById("activitySearch").oninput = draw;
  draw();
}

async function renderReports(page) {
  page.innerHTML = `
    <h1>Reports</h1>
    <div class="toolbar">
      <select id="reportKey">${state.lookups.reports.map(r => `<option value="${r.value}" ${state.reportKey === r.value ? "selected" : ""}>${r.label}</option>`).join("")}</select>
      <div class="actions">
        <button class="primary" id="printReport">Print</button>
        <button class="secondary" id="exportCsv">Export CSV</button>
        <button class="secondary" id="exportExcel">Export Excel</button>
      </div>
    </div>
    <div class="member-filters report-filters">
      <input id="reportSearch" placeholder="Search" value="${state.reportQuery.replaceAll('"', "&quot;")}" />
      <select id="reportType"><option ${state.reportType === "All types" ? "selected" : ""}>All types</option>${state.lookups.types.map(t => `<option ${state.reportType === t.label ? "selected" : ""}>${t.label}</option>`).join("")}</select>
      <select id="reportStatus"><option ${state.reportStatus === "All statuses" ? "selected" : ""}>All statuses</option>${state.lookups.statuses.map(s => `<option ${state.reportStatus === s.label ? "selected" : ""}>${s.label}</option>`).join("")}</select>
      <select id="reportPaid"><option ${state.reportPaid === "All dues" ? "selected" : ""}>All dues</option><option ${state.reportPaid === "Paid" ? "selected" : ""}>Paid</option><option ${state.reportPaid === "Unpaid" ? "selected" : ""}>Unpaid</option></select>
    </div>
    <h2 id="reportTitle"></h2>
    <div class="table-wrap" id="reportTable"></div>
    <p class="subtitle" id="reportStatus"></p>`;
  const load = async () => {
    state.reportKey = document.getElementById("reportKey").value;
    state.reportQuery = document.getElementById("reportSearch").value;
    state.reportType = document.getElementById("reportType").value;
    state.reportStatus = document.getElementById("reportStatus").value;
    state.reportPaid = document.getElementById("reportPaid").value;
    const report = await api("/api/reports/" + state.reportKey + reportQueryString());
    if (state.tableSort.reports && state.tableSort.reports.column >= report.columns.length) {
      delete state.tableSort.reports;
    }
    document.getElementById("reportTitle").textContent = report.title;
    const paintReport = () => {
      document.getElementById("reportTable").innerHTML = table(report.columns, report.rows, "", "reports");
      bindSortableTables(page);
    };
    tableRefreshers.reports = paintReport;
    paintReport();
    document.getElementById("reportStatus").textContent = `${report.rows.length} row(s)`;
  };
  document.getElementById("reportKey").onchange = load;
  ["reportSearch", "reportType", "reportStatus", "reportPaid"].forEach(id => {
    document.getElementById(id).oninput = load;
    document.getElementById(id).onchange = load;
  });
  document.getElementById("printReport").onclick = () => window.print();
  document.getElementById("exportCsv").onclick = () => download(`/api/reports/${state.reportKey}/export${reportQueryString("csv")}`);
  document.getElementById("exportExcel").onclick = () => download(`/api/reports/${state.reportKey}/export${reportQueryString("xlsx")}`);
  await load();
}

function renderImport(page) {
  page.innerHTML = `
    <h1>Import / Export</h1>
    <div class="card" style="margin-bottom:12px">
      <h2>Members</h2>
      <div class="actions">
        <button class="secondary" data-download="/api/export/members?format=csv">Export CSV</button>
        <button class="secondary" data-download="/api/export/members?format=xlsx">Export Excel</button>
        <button class="primary" id="importMembers">Import CSV or Excel</button>
        <button class="secondary" data-download="/api/export/member-template?format=csv">CSV template</button>
        <button class="secondary" data-download="/api/export/member-template?format=xlsx">Excel template</button>
      </div>
    </div>
    <div class="card" style="margin-bottom:12px">
      <h2>Payments</h2>
      <div class="actions">
        <button class="secondary" data-download="/api/export/payments?format=csv">Export CSV</button>
        <button class="secondary" data-download="/api/export/payments?format=xlsx">Export Excel</button>
        <button class="primary" id="importPayments">Import CSV or Excel</button>
        <button class="secondary" data-download="/api/export/payment-template?format=csv">CSV template</button>
        <button class="secondary" data-download="/api/export/payment-template?format=xlsx">Excel template</button>
      </div>
    </div>
    <div class="card" style="margin-bottom:12px">
      <h2>Database and application backup</h2>
      <div class="actions">
        <button class="primary" data-download="/api/backup">Back up database</button>
        <button class="danger" id="restoreBackup">Restore backup</button>
      </div>
    </div>
    <p id="importStatus"></p>
    <input type="file" id="hiddenFile" class="hidden" />`;
  page.querySelectorAll("[data-download]").forEach(button => button.onclick = () => download(button.dataset.download));
  document.getElementById("importMembers").onclick = () => pickFile(file => uploadImport("/api/import/members", file));
  document.getElementById("importPayments").onclick = () => pickFile(file => uploadImport("/api/import/payments", file));
  document.getElementById("restoreBackup").onclick = () => {
    if (!confirm("Restore replaces the current database and application scans. Continue?")) return;
    pickFile(async file => {
      const data = new FormData();
      data.append("file", file);
      const result = await api("/api/restore", { method: "POST", body: data });
      document.getElementById("importStatus").textContent = result.message;
    });
  };
}

async function uploadImport(path, file) {
  const data = new FormData();
  data.append("file", file);
  const result = await api(path, { method: "POST", body: data });
  document.getElementById("importStatus").textContent = result.summary + (result.errors?.length ? "\n" + result.errors.join("\n") : "");
}

function pickFile(handler) {
  const input = document.getElementById("hiddenFile");
  input.value = "";
  input.onchange = () => { if (input.files[0]) handler(input.files[0]); };
  input.click();
}

async function renderSettings(page) {
  const settings = await api("/api/settings");
  const officers = await api("/api/officers");
  page.innerHTML = `
    <h1>Settings</h1>
    <form class="card" id="settingsForm" style="margin-bottom:12px">
      <h2>Post and dues</h2>
      ${field("Post name", "postName", settings.postName)}
      <div class="grid-4">
        ${field("VFW Post annual dues", "postRate", settings.postRate)}
        ${field("Auxiliary annual dues", "auxiliaryRate", settings.auxiliaryRate)}
        ${field("Associate annual dues", "associateRate", settings.associateRate)}
        ${field("Social annual dues", "socialRate", settings.socialRate)}
      </div>
      <h2>Social sponsorship</h2>
      <p class="subtitle">Set how many new Social members one person of each membership type may sponsor from January 1 through December 31. Use 0 if that type cannot sponsor. Leave a box blank for no yearly limit. The count starts over on January 1.</p>
      <div class="grid-4">
        ${field("VFW Post", "sponsorLimitPost", settings.sponsorLimitPost)}
        ${field("VFW Auxiliary", "sponsorLimitAuxiliary", settings.sponsorLimitAuxiliary)}
        ${field("Associate", "sponsorLimitAssociate", settings.sponsorLimitAssociate)}
        ${field("Social", "sponsorLimitSocial", settings.sponsorLimitSocial)}
      </div>
      <h2>Proration</h2>
      <label class="check"><input type="checkbox" name="prorationEnabled" ${settings.prorationEnabled ? "checked" : ""} /> Enable proration for payments after the cutoff date</label>
      <div class="grid-4">
        ${field("Cutoff month", "cutoffMonth", settings.cutoffMonth, "number")}
        ${field("Cutoff day", "cutoffDay", settings.cutoffDay, "number")}
        <div>
          <label>Charge after the cutoff</label>
          <select name="chargeMode">
            <option value="Half" ${settings.chargeMode === "Half" ? "selected" : ""}>Half of the annual dues</option>
            <option value="Percent" ${settings.chargeMode === "Percent" ? "selected" : ""}>Percent of the annual dues</option>
            <option value="FixedAmount" ${settings.chargeMode === "FixedAmount" ? "selected" : ""}>Fixed amount</option>
          </select>
        </div>
        ${field("Percent of annual dues", "prorationPercent", settings.prorationPercent)}
        ${field("Fixed amount", "prorationFixedAmount", settings.prorationFixedAmount)}
      </div>
      <div class="row">
        ${["VfwPost", "VfwAuxiliary", "Associate", "Social"].map(type => `<label class="check"><input type="checkbox" name="prorationTypes" value="${type}" ${settings.prorationTypes.includes(type) ? "checked" : ""} /> ${type}</label>`).join("")}
      </div>
      <button class="primary" type="submit">Save post, dues, and proration</button>
    </form>
    <form class="card" id="pluginForm" style="margin-bottom:12px">
      <h2>Plugins</h2>
      <p class="subtitle">Plugins stay off until you turn them on.</p>
      ${(settings.plugins || []).map(plugin => `<label class="check"><input type="checkbox" name="plugin" value="${escapeHtml(plugin.id)}" ${plugin.enabled ? "checked" : ""} /> ${escapeHtml(plugin.name)}</label>`).join("")}
      <button class="primary" type="submit">Save plugins</button>
    </form>
    <form class="card" id="networkForm" style="margin-bottom:12px">
      <h2>Network</h2>
      <label class="check"><input type="checkbox" name="webUiEnabled" ${settings.webUiEnabled ? "checked" : ""} /> Enable web UI</label>
      <label class="check"><input type="checkbox" name="apiEnabled" ${settings.apiEnabled ? "checked" : ""} /> Enable API</label>
      <label>Access</label>
      <select name="accessMode">
        <option value="localhost" ${settings.accessMode === "localhost" ? "selected" : ""}>This computer only (localhost)</option>
        <option value="network" ${settings.accessMode === "network" ? "selected" : ""}>Local network</option>
      </select>
      ${field("Port", "port", settings.port, "number")}
      <p>${escapeHtml(settings.serverStatus)}</p>
      <p class="muted">${(settings.accessUrls || []).map(escapeHtml).join("<br>")}</p>
      <button class="primary" type="submit">Save network settings</button>
    </form>
    <div class="card" style="margin-bottom:12px">
      <h2>Accounts</h2>
      <div id="officerTable"></div>
      <form id="officerForm" class="grid-4" style="margin-top:12px">
        ${field("Name", "displayName", "")}
        ${field("Username", "username", "")}
        ${field("Password", "password", "", "password")}
        <div>
          <label>Role</label>
          <select name="role">${(state.lookups.roles || []).map(r => `<option value="${r.value}">${r.label}</option>`).join("")}</select>
        </div>
        <div><label>&nbsp;</label><button class="primary" type="submit">Add account</button></div>
      </form>
    </div>
    <div class="card" id="updateCard" style="margin-bottom:12px">
      <h2>Updates</h2>
      <p class="subtitle">Check GitHub releases and install a newer version after you approve it. Membership records stay on this computer. This computer is running version ${escapeHtml(settings.version || "")}.</p>
      <button class="secondary" id="checkUpdates" type="button">Check for updates</button>
    </div>
    <form class="card" id="passwordForm">
      <h2>Change your password</h2>
      ${field("Current password", "currentPassword", "", "password")}
      ${field("New password", "newPassword", "", "password")}
      <button class="secondary" type="submit">Update password</button>
    </form>
    <p class="error" id="settingsError"></p>
    <p class="ok" id="settingsStatus"></p>`;
  const paintOfficers = () => {
    document.getElementById("officerTable").innerHTML = table(
      ["Name", "Username", "Role"],
      officers.map(o => [o.displayName, o.username, o.roleName]),
      "",
      "officers");
    bindSortableTables(page);
  };
  tableRefreshers.officers = paintOfficers;
  paintOfficers();
  document.getElementById("settingsForm").onsubmit = async event => {
    event.preventDefault();
    const form = event.target;
    try {
      await api("/api/settings", {
        method: "PUT",
        body: JSON.stringify({
          postName: form.postName.value,
          postRate: Number(form.postRate.value),
          auxiliaryRate: Number(form.auxiliaryRate.value),
          associateRate: Number(form.associateRate.value),
          socialRate: Number(form.socialRate.value),
          sponsorLimitPost: form.sponsorLimitPost.value,
          sponsorLimitAuxiliary: form.sponsorLimitAuxiliary.value,
          sponsorLimitAssociate: form.sponsorLimitAssociate.value,
          sponsorLimitSocial: form.sponsorLimitSocial.value,
          prorationEnabled: form.prorationEnabled.checked,
          cutoffMonth: Number(form.cutoffMonth.value),
          cutoffDay: Number(form.cutoffDay.value),
          chargeMode: form.chargeMode.value,
          prorationPercent: Number(form.prorationPercent.value),
          prorationFixedAmount: Number(form.prorationFixedAmount.value),
          prorationTypes: [...form.querySelectorAll("input[name=prorationTypes]:checked")].map(input => input.value)
        })
      });
      state.officer.postName = form.postName.value;
      document.getElementById("settingsStatus").textContent = "Post name, dues amounts, proration, and Social sponsorship limits saved.";
    } catch (error) {
      document.getElementById("settingsError").textContent = error.message;
    }
  };
  document.getElementById("pluginForm").onsubmit = async event => {
    event.preventDefault();
    try {
      const saved = await api("/api/settings/plugins", {
        method: "PUT",
        body: JSON.stringify({
          plugins: [...event.target.querySelectorAll("input[name=plugin]")].map(input => ({ id: input.value, enabled: input.checked }))
        })
      });
      state.officer = await api("/api/auth/me");
      document.getElementById("settingsStatus").textContent = "Plugins saved.";
      render();
    } catch (error) {
      document.getElementById("settingsError").textContent = error.message;
    }
  };
  document.getElementById("networkForm").onsubmit = async event => {
    event.preventDefault();
    const form = event.target;
    try {
      await api("/api/settings/network", {
        method: "PUT",
        body: JSON.stringify({
          webUiEnabled: form.webUiEnabled.checked,
          apiEnabled: form.apiEnabled.checked,
          accessMode: form.accessMode.value,
          port: Number(form.port.value)
        })
      });
      document.getElementById("settingsStatus").textContent = "Network settings saved. Reloading...";
      setTimeout(() => location.reload(), 800);
    } catch (error) {
      document.getElementById("settingsError").textContent = error.message;
    }
  };
  document.getElementById("officerForm").onsubmit = async event => {
    event.preventDefault();
    const form = event.target;
    try {
      await api("/api/officers", {
        method: "POST",
        body: JSON.stringify({
          displayName: form.displayName.value,
          username: form.username.value,
          password: form.password.value,
          role: form.role.value
        })
      });
      renderSettings(page);
    } catch (error) {
      document.getElementById("settingsError").textContent = error.message;
    }
  };
  document.getElementById("checkUpdates").onclick = async () => {
    const status = document.getElementById("settingsStatus");
    const error = document.getElementById("settingsError");
    status.textContent = "Checking GitHub releases...";
    error.textContent = "";
    try {
      const update = await api("/api/updates");
      if (update.error) throw new Error(update.error);
      if (!update.available) {
        status.textContent = `Version ${update.currentVersion} is current.`;
        return;
      }
      const install = window.confirm(`Version ${update.version} is available.\n\n${update.notes || ""}\n\nInstall this update now?`);
      if (!install) {
        status.textContent = "Update was not installed.";
        return;
      }
      status.textContent = "Downloading the update...";
      const result = await api("/api/updates/install", { method: "POST", body: "{}" });
      status.textContent = result.message || "Installing the update.";
    } catch (updateError) {
      error.textContent = updateError.message;
    }
  };
  document.getElementById("passwordForm").onsubmit = async event => {
    event.preventDefault();
    const form = event.target;
    try {
      await api("/api/auth/password", {
        method: "POST",
        body: JSON.stringify({ currentPassword: form.currentPassword.value, newPassword: form.newPassword.value })
      });
      document.getElementById("settingsStatus").textContent = "Password updated.";
    } catch (error) {
      document.getElementById("settingsError").textContent = error.message;
    }
  };
}

function digitsOnly(value) {
  return String(value || "").replace(/\D/g, "");
}

function formatPhoneInput(value) {
  let digits = digitsOnly(value);
  if (digits.length === 11 && digits.startsWith("1")) digits = digits.slice(1);
  else if (digits.length > 11 && digits.startsWith("1")) digits = digits.slice(1);
  if (digits.length > 10) digits = digits.slice(0, 10);
  if (!digits) return "";
  if (digits.length <= 3) return `(${digits}`;
  if (digits.length <= 6) return `(${digits.slice(0, 3)}) ${digits.slice(3)}`;
  return `(${digits.slice(0, 3)}) ${digits.slice(3, 6)}-${digits.slice(6)}`;
}

function bindContactInputs(root = document) {
  root.querySelectorAll('input[name="phone"]').forEach(input => {
    input.setAttribute("inputmode", "tel");
    input.setAttribute("maxlength", "14");
    input.setAttribute("autocomplete", "tel");
    input.setAttribute("placeholder", "(555) 111-2222");
    input.value = formatPhoneInput(input.value);
    if (input.dataset.phoneBound) return;
    input.dataset.phoneBound = "1";
    input.addEventListener("input", () => {
      input.value = formatPhoneInput(input.value);
    });
  });
  root.querySelectorAll('input[name="email"]').forEach(input => {
    input.setAttribute("autocomplete", "email");
    input.setAttribute("spellcheck", "false");
    if (input.dataset.emailBound) return;
    input.dataset.emailBound = "1";
    input.addEventListener("blur", () => {
      input.value = input.value.trim();
    });
  });
}

function field(label, name, value, type = "text") {
  const shown = name === "phone" ? formatPhoneInput(value) : (value ?? "");
  return `<div><label>${label}</label><input name="${name}" type="${type}" value="${escapeHtml(shown)}" /></div>`;
}

function table(headers, rows, extraClass = "", sortId = "") {
  const ordered = sortId
    ? sortedRows(rows || [], state.tableSort[sortId], (row, column) => row[column])
    : (rows || []);
  const sortAttr = sortId ? ` data-sort-id="${escapeHtml(sortId)}"` : "";
  return `<div class="table-wrap ${extraClass}"><table${sortAttr}><thead><tr>${headerCells(headers, sortId)}</tr></thead><tbody>${
    ordered.map(row => `<tr>${row.map(cell => `<td>${escapeHtml(cell)}</td>`).join("")}</tr>`).join("")
  }</tbody></table></div>`;
}

function headerCells(headers, sortId) {
  const sort = sortId ? state.tableSort[sortId] : null;
  return headers.map((header, index) => {
    const active = !!(sort && sort.column === index);
    const mark = active ? (sort.dir < 0 ? " ▼" : " ▲") : "";
    return `<th data-column="${index}"${active ? ` class="sorted"` : ""}>${escapeHtml(header)}${mark}</th>`;
  }).join("");
}

function sortedRows(rows, sort, valueAt) {
  const list = [...(rows || [])];
  if (!sort || sort.column === null || sort.column === undefined) return list;
  return list.sort((left, right) => compareSortValues(valueAt(left, sort.column), valueAt(right, sort.column)) * sort.dir);
}

function compareSortValues(left, right) {
  const a = sortValue(left);
  const b = sortValue(right);
  if (a.empty || b.empty) {
    if (a.empty && b.empty) return 0;
    return a.empty ? 1 : -1;
  }
  if (a.kind === b.kind && (a.kind === "number" || a.kind === "date")) return a.value - b.value;
  return String(a.value).localeCompare(String(b.value), undefined, { numeric: true, sensitivity: "base" });
}

function sortValue(value) {
  if (value === null || value === undefined) return { empty: true };
  if (value instanceof Date && !Number.isNaN(value.getTime())) return { kind: "date", value: value.getTime() };
  const text = String(value).trim();
  if (!text || text === "—" || text === "-") return { empty: true };
  if (/^\d{4}-\d{2}-\d{2}/.test(text)) {
    const time = Date.parse(text);
    if (!Number.isNaN(time)) return { kind: "date", value: time };
  }
  const rangeStart = text.split("–")[0].trim();
  if (/[A-Za-z]{3}/.test(rangeStart) && /\d{4}/.test(rangeStart)) {
    const time = Date.parse(rangeStart);
    if (!Number.isNaN(time)) return { kind: "date", value: time };
  }
  const numeric = text.replace(/[$,]/g, "");
  if (/^-?\d+(\.\d+)?$/.test(numeric)) return { kind: "number", value: Number(numeric) };
  return { kind: "text", value: text };
}

function bindSortableTables(root = document) {
  root.querySelectorAll("table[data-sort-id]").forEach(tableEl => {
    const sortId = tableEl.dataset.sortId;
    tableEl.querySelectorAll("thead th").forEach(th => {
      th.onclick = event => {
        event.preventDefault();
        event.stopPropagation();
        const column = Number(th.dataset.column);
        const current = state.tableSort[sortId];
        state.tableSort[sortId] = current && current.column === column
          ? { column, dir: current.dir * -1 }
          : { column, dir: 1 };
        const refresh = tableRefreshers[sortId];
        if (typeof refresh === "function") refresh();
      };
    });
  });
}

function paintInventoryItems(rows, selectedItemId) {
  const ordered = sortedRows(rows, state.tableSort.inventory, (row, column) => [
    row.sku, row.name, row.categoryName, row.unitName, row.onHand, row.parLevel, row.reorderPoint, row.vendorName
  ][column]);
  tableRefreshers.inventory = () => paintInventoryItems(rows, selectedItemId);
  document.getElementById("inventoryTable").innerHTML = table(
    ["SKU", "Name", "Category", "Unit", "On hand", "Par", "Reorder", "Vendor"],
    ordered.map(row => [row.sku, row.name, row.categoryName, row.unitName, row.onHand, row.parLevel, row.reorderPoint, row.vendorName]),
    "",
    "inventory");
  document.querySelectorAll("#inventoryTable tbody tr").forEach((tr, index) => {
    tr.onclick = () => fillItemForm(ordered[index]);
  });
  bindSortableTables(document.getElementById("inventoryTable"));
  if (selectedItemId) {
    const selected = ordered.find(row => row.id === selectedItemId);
    if (selected) fillItemForm(selected);
  }
}

function showModal(html) {
  closeModal();
  const backdrop = document.createElement("div");
  backdrop.className = "modal-backdrop";
  backdrop.id = "modal";
  backdrop.innerHTML = `<div class="modal">${html}</div>`;
  document.body.appendChild(backdrop);
}

function closeModal() {
  document.getElementById("modal")?.remove();
}

function fileNameFromDisposition(disposition, fallback) {
  const encoded = disposition.match(/filename\*=(?:UTF-8''|utf-8'')([^;]+)/i);
  if (encoded) {
    try {
      return decodeURIComponent(encoded[1].trim().replace(/^"|"$/g, ""));
    } catch {
      return encoded[1].trim();
    }
  }
  const quoted = disposition.match(/filename="([^"]+)"/i);
  if (quoted) return quoted[1];
  const plain = disposition.match(/filename=([^;]+)/i);
  return plain ? plain[1].trim().replace(/^"|"$/g, "") : fallback;
}

async function download(path) {
  const response = await fetch(path, { credentials: "include" });
  if (!response.ok) {
    alert("The download failed.");
    return;
  }
  const blob = await response.blob();
  const url = URL.createObjectURL(blob);
  const link = document.createElement("a");
  link.href = url;
  link.download = fileNameFromDisposition(response.headers.get("content-disposition") || "", "download");
  link.click();
  URL.revokeObjectURL(url);
}

const kiosk = { view: "search", query: "", results: [], member: null, quote: null, message: "", sponsors: [] };

function kioskMethods() {
  return (state.lookups.methods || []).filter(method => method.value !== "Other");
}

function kioskQuoteDate(form) {
  return form?.periodStart?.value || isoDate(new Date());
}

function applyKioskQuote(form, quote) {
  kiosk.quote = quote;
  document.getElementById("kioskQuote").textContent = quote.summary || "";
  form.amount.value = Number(quote.amount || 0).toFixed(2);
  form.periodStart.value = isoDate(quote.periodStart);
  form.periodEnd.value = isoDate(quote.periodEnd);
}

async function refreshKioskAddQuote() {
  const form = document.getElementById("kioskAddForm");
  const quote = await api("/api/payments/quote-new?" + new URLSearchParams({
    type: form.type.value,
    date: kioskQuoteDate(form),
    life: "false"
  }));
  applyKioskQuote(form, quote);
}

async function refreshKioskRenewQuote() {
  const form = document.getElementById("kioskRenew");
  const quote = await api(`/api/members/${kiosk.member.id}/quote?date=${kioskQuoteDate(form)}`);
  applyKioskQuote(form, quote);
}

function renderKiosk() {
  app.innerHTML = `
    <div class="kiosk">
      <header class="kiosk-top">
        <div>
          <h1>${escapeHtml(state.officer.postName)}</h1>
          <p class="subtitle">${escapeHtml(state.officer.displayName)}</p>
        </div>
        <div class="kiosk-signout">
          <button class="secondary" id="kioskSignOut">Sign out</button>
          <div class="nav-version">Version ${escapeHtml(state.officer.version || "")}</div>
        </div>
      </header>
      <div id="kioskBody"></div>
    </div>`;
  document.getElementById("kioskSignOut").onclick = signOut;
  if (kiosk.view === "add") renderKioskAdd();
  else if (kiosk.view === "renew") renderKioskRenew();
  else if (kiosk.view === "update") renderKioskUpdate();
  else if (kiosk.view === "done") renderKioskDone();
  else renderKioskSearch();
}

function renderKioskSearch() {
  const body = document.getElementById("kioskBody");
  body.innerHTML = `
    <input id="kioskSearch" class="kiosk-search" placeholder="Name, member number, phone, or email" value="${escapeHtml(kiosk.query)}" />
    <div class="kiosk-actions">
      <button class="primary big" id="kioskAdd">Add member</button>
    </div>
    <div id="kioskResults"></div>`;
  const input = document.getElementById("kioskSearch");
  input.oninput = () => {
    kiosk.query = input.value;
    searchKiosk();
  };
  document.getElementById("kioskAdd").onclick = async () => {
    kiosk.sponsors = await api("/api/members/sponsors");
    kiosk.quote = await api("/api/payments/quote-new?" + new URLSearchParams({ type: "VfwPost", date: isoDate(new Date()), life: "false" }));
    kiosk.view = "add";
    renderKiosk();
  };
  paintKioskResults();
  if (kiosk.query) searchKiosk();
  input.focus();
}

async function searchKiosk() {
  const query = kiosk.query.trim();
  kiosk.results = query ? await api("/api/members?" + new URLSearchParams({ q: query })) : [];
  paintKioskResults();
}

function kioskCanRenew(row) {
  return !(row.isLifeMember || row.paidLabel === "Life" || row.statusName === "Deceased" || row.statusName === "Transferred");
}

function paintKioskResults() {
  const host = document.getElementById("kioskResults");
  if (!host) return;
  if (!kiosk.query.trim()) {
    host.innerHTML = "";
    return;
  }
  if (!kiosk.results.length) {
    host.innerHTML = `<p class="muted">No members match that search.</p>`;
    return;
  }
  host.innerHTML = kiosk.results.map(row => `
    <article class="kiosk-card">
      <h2>${escapeHtml(row.firstName)} ${escapeHtml(row.lastName)}</h2>
      <p>${escapeHtml(row.localMemberNumber)} · ${escapeHtml(row.membershipTypeName)} · ${escapeHtml(row.statusName)}</p>
      <p>${row.paidLabel === "Life" ? "Life" : `${escapeHtml(row.paidLabel)} until ${escapeHtml(row.periodEndLabel)}`}</p>
      <p>${escapeHtml(row.phone || "No phone")} · ${escapeHtml(row.email || "No email")}</p>
      <div class="kiosk-card-actions">
        <button class="secondary big" data-update="${row.id}">Update</button>
        ${kioskCanRenew(row) ? `<button class="primary big" data-renew="${row.id}">Renew</button>` : ""}
      </div>
    </article>`).join("");
  host.querySelectorAll("[data-update]").forEach(button => {
    button.onclick = () => openKioskUpdate(Number(button.dataset.update));
  });
  host.querySelectorAll("[data-renew]").forEach(button => {
    button.onclick = () => openKioskRenew(Number(button.dataset.renew));
  });
}

async function openKioskUpdate(id) {
  kiosk.member = await api("/api/members/" + id);
  kiosk.sponsors = kiosk.member.type === "Social"
    ? await api("/api/members/sponsors?" + new URLSearchParams({
        excludeId: String(id),
        includeId: kiosk.member.sponsorId ? String(kiosk.member.sponsorId) : ""
      }))
    : [];
  kiosk.view = "update";
  renderKiosk();
}

async function openKioskRenew(id) {
  kiosk.member = await api("/api/members/" + id);
  if (!kioskCanRenew(kiosk.member)) {
    kiosk.view = "search";
    renderKiosk();
    return;
  }
  kiosk.quote = await api(`/api/members/${id}/quote?date=${isoDate(new Date())}`);
  kiosk.view = "renew";
  renderKiosk();
}

function renderKioskRenew() {
  const member = kiosk.member;
  const quote = kiosk.quote;
  document.getElementById("kioskBody").innerHTML = `
    <button class="secondary" id="kioskBack">Back to search</button>
    <article class="kiosk-card">
      <h2>${escapeHtml(member.firstName)} ${escapeHtml(member.lastName)}</h2>
      <p>${escapeHtml(member.localMemberNumber)} · ${escapeHtml(member.membershipTypeName)} · ${escapeHtml(member.statusName)}</p>
      <p>${member.paidLabel === "Life" ? "Life" : `${escapeHtml(member.paidLabel)} until ${escapeHtml(member.periodEndLabel)}`}</p>
      <p>${escapeHtml(member.phone || "No phone")} · ${escapeHtml(member.email || "No email")}</p>
    </article>
    <form id="kioskRenew" class="card">
      <h2>Renew membership</h2>
      <p class="muted" id="kioskQuote">${escapeHtml(quote.summary || "")}</p>
      ${field("Period start", "periodStart", isoDate(quote.periodStart), "date")}
      ${field("Period end", "periodEnd", isoDate(quote.periodEnd), "date")}
      ${field("Amount", "amount", Number(quote.amount || 0).toFixed(2))}
      <label>Method</label>
      <select name="method">${kioskMethods().map(m => `<option value="${m.value}">${m.label}</option>`).join("")}</select>
      <p class="error" id="kioskError"></p>
      <button class="primary big" type="submit">Save payment</button>
    </form>`;
  document.getElementById("kioskBack").onclick = () => { kiosk.view = "search"; renderKiosk(); };
  document.querySelector("#kioskRenew [name=periodStart]").onchange = () => refreshKioskRenewQuote();
  document.getElementById("kioskRenew").onsubmit = async event => {
    event.preventDefault();
    const form = event.target;
    try {
      await api(`/api/members/${member.id}/payments`, {
        method: "POST",
        body: JSON.stringify({
          paymentDate: isoDate(new Date()),
          amount: Number(form.amount.value),
          method: form.method.value,
          periodStart: form.periodStart.value,
          periodEnd: form.periodEnd.value,
          notes: "Renewed at the membership desk"
        })
      });
      kiosk.message = `${member.firstName} ${member.lastName} is renewed.`;
      kiosk.view = "done";
      renderKiosk();
    } catch (error) {
      document.getElementById("kioskError").textContent = error.message;
    }
  };
}

function renderKioskAdd() {
  const quote = kiosk.quote;
  document.getElementById("kioskBody").innerHTML = `
    <button class="secondary" id="kioskBack">Back to search</button>
    <form id="kioskAddForm" class="card">
      <h2>Add member</h2>
      ${field("First name", "firstName", "")}
      ${field("Last name", "lastName", "")}
      <label>Membership type</label>
      <select name="type" id="kioskType">${state.lookups.types.map(t => `<option value="${t.value}">${t.label}</option>`).join("")}</select>
      ${field("Phone", "phone", "")}
      ${field("Email", "email", "")}
      <div id="kioskSponsor" class="hidden">
        <label>Sponsor</label>
        ${sponsorPickerMarkup()}
      </div>
      <p class="muted" id="kioskQuote">${escapeHtml(quote.summary || "")}</p>
      ${field("Period start", "periodStart", isoDate(quote.periodStart), "date")}
      ${field("Period end", "periodEnd", isoDate(quote.periodEnd), "date")}
      ${field("Amount", "amount", Number(quote.amount || 0).toFixed(2))}
      <label>Method</label>
      <select name="method">${kioskMethods().map(m => `<option value="${m.value}">${m.label}</option>`).join("")}</select>
      <p class="error" id="kioskError"></p>
      <button class="primary big" type="submit">Save member and payment</button>
    </form>`;
  bindSponsorPicker(document.getElementById("kioskAddForm"), kiosk.sponsors, null, "Choose a sponsor");
  bindContactInputs(document.getElementById("kioskAddForm"));
  const type = document.getElementById("kioskType");
  const refreshSponsor = () => document.getElementById("kioskSponsor").classList.toggle("hidden", type.value !== "Social");
  type.onchange = async () => {
    refreshSponsor();
    await refreshKioskAddQuote();
  };
  document.querySelector("#kioskAddForm [name=periodStart]").onchange = () => refreshKioskAddQuote();
  refreshSponsor();
  document.getElementById("kioskBack").onclick = () => { kiosk.view = "search"; renderKiosk(); };
  document.getElementById("kioskAddForm").onsubmit = async event => {
    event.preventDefault();
    const form = event.target;
    try {
      const saved = await api("/api/members", {
        method: "POST",
        body: JSON.stringify({
          firstName: form.firstName.value,
          lastName: form.lastName.value,
          type: form.type.value,
          status: "Active",
          joinDate: isoDate(new Date()),
          periodStart: form.periodStart.value,
          periodEnd: form.periodEnd.value,
          phone: form.phone.value,
          email: form.email.value,
          sponsorId: form.sponsorId && form.sponsorId.value ? Number(form.sponsorId.value) : null,
          recordOpeningPayment: true,
          openingAmount: Number(form.amount.value),
          openingMethod: form.method.value
        })
      });
      kiosk.message = `${saved.firstName} ${saved.lastName} was added as ${saved.localMemberNumber}.`;
      kiosk.view = "done";
      renderKiosk();
    } catch (error) {
      document.getElementById("kioskError").textContent = error.message;
    }
  };
}

function renderKioskUpdate() {
  const member = kiosk.member;
  document.getElementById("kioskBody").innerHTML = `
    <button class="secondary" id="kioskBack">Back to search</button>
    <form id="kioskUpdate" class="card">
      <h2>Update member</h2>
      <p>${escapeHtml(member.localMemberNumber)} · ${escapeHtml(member.membershipTypeName)} · ${escapeHtml(member.statusName)}</p>
      ${field("First name", "firstName", member.firstName)}
      ${field("Last name", "lastName", member.lastName)}
      ${field("National member number", "nationalMemberNumber", member.nationalMemberNumber)}
      ${field("Street address", "streetAddress", member.streetAddress)}
      ${field("City", "city", member.city)}
      ${field("State", "state", member.state)}
      ${field("ZIP", "postalCode", member.postalCode)}
      ${field("Phone", "phone", member.phone)}
      ${field("Email", "email", member.email)}
      ${field("Date of birth", "dateOfBirth", isoDate(member.dateOfBirth), "date")}
      ${field("Branch of service", "branchOfService", member.branchOfService)}
      ${member.type === "Social" ? `
        <label>Sponsor</label>
        ${sponsorPickerMarkup()}` : ""}
      <p class="error" id="kioskError"></p>
      <button class="primary big" type="submit">Save information</button>
    </form>`;
  document.getElementById("kioskBack").onclick = () => { kiosk.view = "search"; renderKiosk(); };
  if (member.type === "Social") bindSponsorPicker(document.getElementById("kioskUpdate"), kiosk.sponsors, member.sponsorId, "Choose a sponsor");
  bindContactInputs(document.getElementById("kioskUpdate"));
  document.getElementById("kioskUpdate").onsubmit = async event => {
    event.preventDefault();
    const form = event.target;
    try {
      const saved = await api("/api/members/" + member.id, {
        method: "PUT",
        body: JSON.stringify({
          firstName: form.firstName.value,
          lastName: form.lastName.value,
          type: member.type,
          status: member.status,
          joinDate: isoDate(new Date()),
          periodStart: isoDate(new Date()),
          periodEnd: isoDate(new Date()),
          nationalMemberNumber: form.nationalMemberNumber.value,
          streetAddress: form.streetAddress.value,
          city: form.city.value,
          state: form.state.value,
          postalCode: form.postalCode.value,
          phone: form.phone.value,
          email: form.email.value,
          dateOfBirth: form.dateOfBirth.value || null,
          branchOfService: form.branchOfService.value,
          sponsorId: form.sponsorId && form.sponsorId.value ? Number(form.sponsorId.value) : member.sponsorId,
          isLifeMember: member.isLifeMember,
          isGrandfathered: false,
          notes: null,
          recordOpeningPayment: false,
          openingAmount: 0,
          openingMethod: "Cash"
        })
      });
      kiosk.message = `${saved.firstName} ${saved.lastName} was updated.`;
      kiosk.view = "done";
      renderKiosk();
    } catch (error) {
      document.getElementById("kioskError").textContent = error.message;
    }
  };
}

function renderKioskDone() {
  document.getElementById("kioskBody").innerHTML = `
    <article class="kiosk-card">
      <h2>Saved</h2>
      <p>${escapeHtml(kiosk.message)}</p>
      <button class="primary big" id="kioskAgain">Look up another member</button>
    </article>`;
  document.getElementById("kioskAgain").onclick = () => {
    kiosk.view = "search";
    kiosk.query = "";
    kiosk.results = [];
    kiosk.message = "";
    renderKiosk();
  };
}

boot();
