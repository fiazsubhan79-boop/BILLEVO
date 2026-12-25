/**
 * Billevo — Main Frontend Controller
 * Orchestrates Entry Flow (Auth -> Verify -> 3 Welcome Screens -> Home)
 * and all 6 Navbar Pages (Home, Dashboard, Subscriptions, Bills, Expenses, Reports).
 */

(function () {
  const {
    REFERENCE_TODAY,
    formatShortDate,
    formatRs,
    Database,
    Authentication,
    EmailVerification,
    SubscriptionManager,
    BillManager,
    ExpenseManager,
    ReportManager
  } = window.BillevoModels;

  const {
    renderSpendingChart,
    renderBudgetDonutChart,
    renderBillsChart
  } = window.BillevoCharts;

  // Instantiate database & managers
  const db = new Database();
  const auth = new Authentication(db);
  const emailVerify = new EmailVerification(db);
  const subManager = new SubscriptionManager(db);
  const billManager = new BillManager(db);
  const expenseManager = new ExpenseManager(db);
  const reportManager = new ReportManager(db, expenseManager, billManager);

  // UI State
  const state = {
    currentPage: 'home',
    dashFilter: 'all',
    billsFilter: 'all',
    billsSearch: '',
    billsCycle: 'all',
    selectedBillId: null,
    selectedChartMonth: 'Nov',
    welcomeSlide: 0,
    activeReportId: null,
    activeUserId: db.data.session.dbUserId || 1
  };

  async function resolveActiveUserId() {
    const currentUser = auth.getCurrentUser();
    if (currentUser && currentUser.email) {
      try {
        let res = await BackendApi.getUserByEmail(currentUser.email);
        if (!res || !res.ok || !res.user || !res.user.userId) {
          res = await BackendApi.ensureUser({
            name: currentUser.name || currentUser.email.split('@')[0],
            email: currentUser.email,
            password: currentUser.password || 'billevo123'
          });
        }
        if (res && res.ok && res.user && res.user.userId) {
          db.data.session.dbUserId = res.user.userId;
          state.activeUserId = res.user.userId;
          db.save();
          return state.activeUserId;
        }
      } catch {
        // Ignore when offline
      }
    }
    return db.data.session.dbUserId || state.activeUserId;
  }

  async function syncFromBackend() {
    try {
      await resolveActiveUserId();
      const [subsRes, billsRes, expRes] = await Promise.all([
        BackendApi.getSubscriptions(state.activeUserId),
        BackendApi.getBills(state.activeUserId),
        BackendApi.getExpenseSummary(state.activeUserId)
      ]);

      if (subsRes && subsRes.ok && Array.isArray(subsRes.subscriptions) && subsRes.subscriptions.length > 0) {
        const billsList = (billsRes && billsRes.ok && Array.isArray(billsRes.bills)) ? billsRes.bills : [];
        db.data.subscriptions = subsRes.subscriptions.map(s => {
          const matchingBill = billsList.find(b => b.subscriptionId === s.subscriptionId);
          const isPaid = matchingBill ? String(matchingBill.status).toLowerCase() === 'paid' : false;
          return {
            id: `sub_db_${s.subscriptionId}`,
            dbSubscriptionId: s.subscriptionId,
            dbBillId: matchingBill ? matchingBill.billId : null,
            name: s.name,
            amount: Number(s.amount),
            cycle: s.billingCycle || 'Monthly',
            dueDate: String(s.dueDate).slice(0, 10),
            paid: isPaid,
            manualStatus: isPaid ? 'paid' : 'auto',
            paidDate: isPaid ? String(s.dueDate).slice(0, 10) : null
          };
        });
      }

      if (expRes && expRes.ok && Number(expRes.monthlyLimit) > 0) {
        db.data.budgetLimit = Number(expRes.monthlyLimit);
      }

      db.save();
      renderAll();
    } catch {
      // Backend offline — continue smoothly with localStorage data
    }
  }

  const WELCOME_SLIDES = [
    {
      title: 'Track your expenses',
      desc: 'All your subscriptions and bills in one place, with the monthly total.',
      svg: `
        <svg viewBox="0 0 280 175" width="250" height="156" fill="none" xmlns="http://www.w3.org/2000/svg">
          <!-- Donut chart -->
          <circle cx="96" cy="98" r="42" stroke="#7C3AED" stroke-width="24" />
          <path d="M 96 56 A 42 42 0 0 1 135.5 112" stroke="#00A88F" stroke-width="24" stroke-linecap="butt" />
          <circle cx="96" cy="98" r="30" fill="#F3EEFF" />
          <!-- Ascending bars -->
          <rect x="148" y="68" width="18" height="44" rx="4" fill="#B69DF8" />
          <rect x="172" y="48" width="18" height="64" rx="4" fill="#7C3AED" />
          <rect x="196" y="30" width="18" height="82" rx="4" fill="#5B21B6" />
          <!-- Mint upward trend arrow -->
          <path d="M140 58 L174 38 L206 20" stroke="#00A88F" stroke-width="4" stroke-linecap="round" />
          <path d="M196 18 L208 19 L204 30" stroke="#00A88F" stroke-width="4" stroke-linecap="round" stroke-linejoin="round" />
          <!-- Amber coin -->
          <circle cx="222" cy="116" r="17" fill="#FFB703" />
        </svg>
      `
    },
    {
      title: 'Set your budget',
      desc: 'Set a monthly limit and see how much is left before you cross it.',
      svg: `
        <svg viewBox="0 0 280 175" width="250" height="156" fill="none" xmlns="http://www.w3.org/2000/svg">
          <!-- Calendar card -->
          <rect x="116" y="24" width="116" height="96" rx="16" fill="#FFFFFF" stroke="#7C3AED" stroke-width="3" />
          <path d="M116 40 C116 31.16 123.16 24 132 24 H216 C224.84 24 232 31.16 232 40 V54 H116 V40 Z" fill="#7C3AED" />
          <!-- Calendar dots -->
          <circle cx="140" cy="72" r="5" fill="#C4B5FD" />
          <circle cx="164" cy="72" r="5" fill="#C4B5FD" />
          <circle cx="188" cy="72" r="5" fill="#C4B5FD" />
          <circle cx="212" cy="72" r="5" fill="#C4B5FD" />
          <circle cx="140" cy="92" r="5" fill="#C4B5FD" />
          <circle cx="164" cy="92" r="5" fill="#C4B5FD" />
          <circle cx="188" cy="92" r="7" fill="#00A88F" />
          <circle cx="212" cy="92" r="5" fill="#C4B5FD" />
          <circle cx="140" cy="110" r="5" fill="#C4B5FD" />
          <circle cx="164" cy="110" r="5" fill="#C4B5FD" />
          <!-- Stacked amber coins -->
          <ellipse cx="78" cy="134" rx="28" ry="8" fill="#E59A00" />
          <ellipse cx="78" cy="126" rx="28" ry="8" fill="#FFB703" />
          <ellipse cx="78" cy="118" rx="28" ry="8" fill="#E59A00" />
          <ellipse cx="78" cy="110" rx="28" ry="8" fill="#FFB703" />
          <ellipse cx="78" cy="102" rx="28" ry="8" fill="#FFC933" />
        </svg>
      `
    },
    {
      title: 'Manage your bills',
      desc: 'Get email reminders before every due date and mark bills as paid.',
      svg: `
        <svg viewBox="0 0 280 175" width="250" height="156" fill="none" xmlns="http://www.w3.org/2000/svg">
          <!-- Bill sheet -->
          <rect x="98" y="22" width="84" height="128" rx="10" fill="#FFFFFF" stroke="#7C3AED" stroke-width="3" />
          <rect x="114" y="42" width="52" height="5" rx="2.5" fill="#C4B5FD" />
          <rect x="114" y="58" width="40" height="5" rx="2.5" fill="#C4B5FD" />
          <rect x="114" y="74" width="52" height="5" rx="2.5" fill="#C4B5FD" />
          <rect x="114" y="90" width="34" height="5" rx="2.5" fill="#C4B5FD" />
          <!-- Left violet pill -->
          <rect x="62" y="84" width="52" height="22" rx="11" fill="#7C3AED" />
          <!-- Right amber pill -->
          <rect x="180" y="44" width="48" height="22" rx="11" fill="#FFB703" />
          <!-- Bottom-right mint checkmark -->
          <circle cx="152" cy="126" r="16" fill="#00A88F" />
          <path d="M145 126 L150 131 L160 120" stroke="#FFFFFF" stroke-width="3" stroke-linecap="round" stroke-linejoin="round" />
        </svg>
      `
    }
  ];

  /* ========================================================================
     Toast Notification Helper
     ======================================================================== */
  function showToast(title, message, variant = 'mint') {
    const container = document.getElementById('toast-container');
    if (!container) return;

    const toast = document.createElement('div');
    toast.className = `toast ${variant === 'amber' ? 'toast-amber' : variant === 'red' ? 'toast-red' : ''}`;
    toast.innerHTML = `
      <div class="toast-title">${escapeHtml(title)}</div>
      <div class="toast-msg">${escapeHtml(message)}</div>
    `;
    container.appendChild(toast);

    setTimeout(() => {
      toast.style.opacity = '0';
      toast.style.transition = 'opacity 0.2s ease';
      setTimeout(() => toast.remove(), 220);
    }, 3200);
  }

  function escapeHtml(str) {
    return String(str ?? '')
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;');
  }

  /* ========================================================================
     Theme Engine (Dark Default + Light Mode)
     ======================================================================== */
  function applyTheme(theme) {
    const resolved = theme === 'light' ? 'light' : 'dark';
    document.documentElement.setAttribute('data-theme', resolved);
    db.data.theme = resolved;
    db.save();
    // Re-render charts so axis/grid colors stay crisp
    if (!document.getElementById('app-shell').classList.contains('hidden')) {
      renderCharts();
    }
  }

  function toggleTheme() {
    const current = document.documentElement.getAttribute('data-theme');
    applyTheme(current === 'light' ? 'dark' : 'light');
  }

  /* ========================================================================
     Screen & Entry Flow Routing
     ======================================================================== */
  function showAuthScreen(panel = 'login') {
    document.getElementById('view-auth').classList.add('active');
    document.getElementById('view-verify').classList.remove('active');
    document.getElementById('welcome-overlay').classList.add('hidden');
    document.getElementById('app-shell').classList.add('hidden');

    document.getElementById('auth-login-panel').classList.toggle('hidden', panel !== 'login');
    document.getElementById('auth-signup-panel').classList.toggle('hidden', panel !== 'signup');
    document.getElementById('auth-forgot-panel').classList.toggle('hidden', panel !== 'forgot');
    const resetPanel = document.getElementById('auth-reset-panel');
    if (resetPanel) resetPanel.classList.toggle('hidden', panel !== 'reset');
  }

  function showVerifyScreen(email, purpose = 'AccountVerification') {
    document.getElementById('view-auth').classList.remove('active');
    document.getElementById('view-verify').classList.add('active');
    document.getElementById('welcome-overlay').classList.add('hidden');
    document.getElementById('app-shell').classList.add('hidden');

    const titleEl = document.getElementById('verify-title');
    const actionEl = document.getElementById('verify-subtitle-action');
    if (purpose === 'PasswordReset') {
      if (titleEl) titleEl.textContent = 'Verify reset code';
      if (actionEl) actionEl.textContent = 'We sent a 6-digit password reset code to';
    } else if (purpose === 'LoginVerification') {
      if (titleEl) titleEl.textContent = 'Verify your login';
      if (actionEl) actionEl.textContent = 'We sent a 6-digit login OTP to';
    } else {
      if (titleEl) titleEl.textContent = 'Verify your email';
      if (actionEl) actionEl.textContent = 'We sent a 6-digit verification code to';
    }

    document.getElementById('verify-target-email').textContent = email;

    const boxes = Array.from(document.querySelectorAll('#otp-grid .otp-box'));
    boxes.forEach(b => { b.value = ''; });
    if (boxes[0]) boxes[0].focus();
  }

  function showWelcomeModal(startIndex = 0) {
    state.welcomeSlide = startIndex;
    renderWelcomeSlide();
    document.getElementById('welcome-overlay').classList.remove('hidden');
  }

  function hideWelcomeModal() {
    document.getElementById('welcome-overlay').classList.add('hidden');
  }

  function enterApp({ showTourIfNeeded = true } = {}) {
    document.getElementById('view-auth').classList.remove('active');
    document.getElementById('view-verify').classList.remove('active');
    document.getElementById('app-shell').classList.remove('hidden');

    renderAll();
    navigateTo(state.currentPage || 'home');

    const user = auth.getCurrentUser();
    if (showTourIfNeeded && !user.onboarded) {
      showWelcomeModal(0);
    }
  }

  function navigateTo(pageName) {
    const validPages = ['home', 'dashboard', 'subscriptions', 'bills', 'expenses', 'reports'];
    const target = validPages.includes(pageName) ? pageName : 'home';
    state.currentPage = target;

    document.querySelectorAll('.app-page').forEach(p => {
      p.classList.toggle('active', p.id === `page-${target}`);
    });

    document.querySelectorAll('#main-nav-links .nav-link').forEach(link => {
      link.classList.toggle('active', link.getAttribute('data-page') === target);
    });

    // Close mobile menu if open
    document.getElementById('main-nav-links').classList.remove('open');

    // Scroll nicely to top on page change
    window.scrollTo({ top: 0, behavior: 'smooth' });

    renderAll();
  }

  /* ========================================================================
     Welcome Carousel Rendering
     ======================================================================== */
  function renderWelcomeSlide() {
    const slide = WELCOME_SLIDES[state.welcomeSlide];
    document.getElementById('welcome-illustration').innerHTML = slide.svg;
    document.getElementById('welcome-title').textContent = slide.title;
    document.getElementById('welcome-desc').textContent = slide.desc;

    document.querySelectorAll('#welcome-dots .dot').forEach((dot, idx) => {
      dot.classList.toggle('active', idx === state.welcomeSlide);
    });

    const isLast = state.welcomeSlide === WELCOME_SLIDES.length - 1;
    document.getElementById('btn-welcome-skip').classList.toggle('hidden', isLast);
    document.getElementById('btn-welcome-next').textContent = isLast ? "Let's go" : 'Next';
  }

  /* ========================================================================
     Full App Rendering
     ======================================================================== */
  function renderAll() {
    const user = auth.getCurrentUser();

    // Update user info in navbar
    const homeNameEl = document.getElementById('home-user-name');
    if (homeNameEl) homeNameEl.textContent = user.getFirstName();
    document.getElementById('user-avatar-initial').textContent = user.getInitial();
    document.getElementById('dropdown-user-name').textContent = user.name;
    document.getElementById('dropdown-user-email').textContent = user.email;

    // Ensure selectedBillId points to a valid bill
    const allBills = billManager.getBills('all');
    if (!allBills.some(b => b.id === state.selectedBillId)) {
      const nextUnpaid = billManager.getNextUnpaidBill() || allBills[0];
      state.selectedBillId = nextUnpaid ? nextUnpaid.id : null;
    }

    renderHome();
    renderKPIs();
    renderBudgetWidgets();
    renderBillsTables();
    renderSubscriptionsTable();
    renderRemindersAndEmail();
    renderExpensesSplit();
    renderCharts();
    renderSavedReports();
  }

  function renderHome() {
    const nameEl = document.getElementById('home-next-name');
    if (!nameEl) return;

    const summary = expenseManager.getMonthlySummary();
    const nextBill = billManager.getNextUnpaidBill();

    const dueEl = document.getElementById('home-next-due-text');
    const amtEl = document.getElementById('home-next-amount');
    const pillEl = document.getElementById('home-next-pill');
    const barEl = document.getElementById('home-budget-bar');
    const capEl = document.getElementById('home-budget-caption');

    if (nextBill) {
      const st = nextBill.getStatus();
      nameEl.textContent = nextBill.name;
      dueEl.textContent = nextBill.getDuePhrase();
      dueEl.className = `next-bill-due-text ${
        st.key === 'overdue' ? 'text-red' : st.key === 'due_soon' ? 'text-amber' : 'text-mint'
      }`;
      amtEl.textContent = formatRs(nextBill.amount);
      pillEl.textContent = st.label;
      pillEl.className = `status-pill ${st.pillClass}`;
    } else {
      nameEl.textContent = 'All caught up!';
      dueEl.textContent = 'No unpaid bills this month';
      dueEl.className = 'next-bill-due-text text-mint';
      amtEl.textContent = formatRs(0);
      pillEl.textContent = 'Paid';
      pillEl.className = 'status-pill pill-mint';
    }

    const barWidth = Math.min(100, Math.max(0, summary.percentUsed));
    const fillClass = summary.percentUsed > 100
      ? 'fill-red'
      : summary.percentUsed >= 75
        ? 'fill-amber'
        : 'fill-mint';
    barEl.style.width = `${barWidth}%`;
    barEl.className = `progress-fill ${fillClass}`;
    capEl.textContent = `Budget used: ${summary.percentUsed}%`;
  }

  function renderKPIs() {
    const summary = expenseManager.getMonthlySummary();

    const pairs = [
      ['dash-kpi-total', 'exp-kpi-total', formatRs(summary.totalThisMonth)],
      ['dash-kpi-unpaid', 'exp-kpi-unpaid', String(summary.unpaidCount)],
      ['dash-kpi-left', 'exp-kpi-left', formatRs(summary.budgetLeft)],
      ['dash-kpi-next', 'exp-kpi-next', summary.nextDueLabel]
    ];

    pairs.forEach(([dashId, expId, val]) => {
      const d = document.getElementById(dashId);
      const e = document.getElementById(expId);
      if (d) d.textContent = val;
      if (e) e.textContent = val;
    });

    // Color budget left dynamically
    const leftColor = summary.budgetLeft < 0 ? 'text-red' : 'text-amber';
    ['dash-kpi-left', 'exp-kpi-left'].forEach(id => {
      const el = document.getElementById(id);
      if (el) el.className = `kpi-value ${leftColor}`;
    });
  }

  function renderBudgetWidgets() {
    const summary = expenseManager.getMonthlySummary();
    const pct = Math.min(100, Math.max(0, summary.percentUsed));
    const widthPct = pct;

    const tone = pct >= 100 ? 'red' : pct >= 75 ? 'amber' : 'mint';
    const fillClass = `fill-${tone}`;
    const textClass = `text-${tone}`;
    const statusMessage = pct >= 100
      ? 'You have used 100% of your monthly budget. No budget left.'
      : `You have used ${pct}% of your monthly budget.`;

    [
      {
        ratio: 'exp-budget-ratio',
        pct: 'exp-budget-pct',
        bar: 'exp-budget-bar',
        status: 'exp-budget-status',
        input: 'exp-budget-input'
      }
    ].forEach(ids => {
      const ratioEl = document.getElementById(ids.ratio);
      const pctEl = document.getElementById(ids.pct);
      const bar = document.getElementById(ids.bar);
      const status = document.getElementById(ids.status);
      const input = document.getElementById(ids.input);

      if (ratioEl) ratioEl.textContent = `${formatRs(summary.totalThisMonth)} of ${formatRs(summary.budgetLimit)}`;
      if (pctEl) pctEl.textContent = `${pct}%`;

      if (bar) {
        bar.style.width = `${widthPct}%`;
        bar.className = `progress-fill ${fillClass}`;
      }

      if (status) {
        status.textContent = statusMessage;
        status.className = `budget-status-text ${textClass}`;
      }

      if (input && document.activeElement !== input) {
        input.value = summary.budgetLimit;
      }
    });
  }

  function buildBillRowsHtml(bills, selectable = false) {
    if (!bills.length) {
      return `<tr><td colspan="5" style="text-align:center; color: var(--text-muted); padding: 28px 0;">No bills in this view.</td></tr>`;
    }

    return bills.map(bill => {
      const isSelected = selectable && bill.id === state.selectedBillId;
      const statusBadge = bill.paid
        ? `<span class="status-pill pill-violet">Paid</span>`
        : `<span class="status-pill pill-red">Unpaid</span>`;
      const actionBtn = bill.paid
        ? ''
        : `<button type="button" class="btn btn-sm btn-mint js-toggle-paid" data-id="${bill.id}">Mark as paid</button>`;

      return `
        <tr class="${selectable ? 'selectable-row' : ''} ${isSelected ? 'selected-row' : ''}" data-bill-id="${bill.id}">
          <td>
            <div class="item-title">${escapeHtml(bill.name)}</div>
            <div class="item-meta">${escapeHtml(bill.getRelativeMeta())}</div>
          </td>
          <td>${formatRs(bill.amount)}</td>
          <td>${formatShortDate(bill.dueDate)}</td>
          <td>${statusBadge}</td>
          <td class="text-right">${actionBtn}</td>
        </tr>
      `;
    }).join('');
  }

  function renderBillsTables() {
    const dashBills = billManager.getBills(state.dashFilter);
    const searchQuery = (state.billsSearch || '').trim().toLowerCase();
    const cycleFilter = (state.billsCycle || 'all').toLowerCase();
    const billsPageBills = billManager.getBills(state.billsFilter).filter(bill => {
      if (cycleFilter !== 'all' && (bill.cycle || '').toLowerCase() !== cycleFilter) {
        return false;
      }
      if (!searchQuery) return true;
      const statusLabel = bill.getStatus().label.toLowerCase();
      return (
        bill.name.toLowerCase().includes(searchQuery) ||
        statusLabel.includes(searchQuery) ||
        String(bill.amount).includes(searchQuery) ||
        (bill.cycle || '').toLowerCase().includes(searchQuery)
      );
    });

    const dashTbody = document.getElementById('dash-bills-tbody');
    const billsTbody = document.getElementById('bills-page-tbody');

    if (dashTbody) {
      dashTbody.innerHTML = buildBillRowsHtml(dashBills, true);
      attachBillTableHandlers(dashTbody);
    }

    if (billsTbody) {
      billsTbody.innerHTML = buildBillRowsHtml(billsPageBills, true);
      attachBillTableHandlers(billsTbody);
    }
  }

  function attachBillTableHandlers(tbody) {
    tbody.querySelectorAll('.js-toggle-paid').forEach(btn => {
      btn.addEventListener('click', e => {
        e.stopPropagation();
        const id = btn.getAttribute('data-id');
        const target = billManager.getBillById(id);
        const updated = billManager.togglePaid(id);
        if (updated && updated.paid) {
          const apiBillId = (target && target.dbBillId) ? target.dbBillId : id;
          BackendApi.payBill(apiBillId).catch(() => {});
        }
        if (updated) {
          showToast(
            updated.paid ? 'Bill marked as paid' : 'Bill marked unpaid',
            `${updated.name} (${formatRs(updated.amount)})`,
            updated.paid ? 'mint' : 'amber'
          );
          renderAll();
        }
      });
    });

    tbody.querySelectorAll('tr[data-bill-id]').forEach(row => {
      row.addEventListener('click', () => {
        state.selectedBillId = row.getAttribute('data-bill-id');
        renderBillsTables();
        renderRemindersAndEmail();
      });
    });
  }

  function renderSubscriptionsTable() {
    const bills = billManager.getBills('all');
    const tbody = document.getElementById('subs-tbody');

    if (!bills.length) {
      tbody.innerHTML = `<tr><td colspan="5" style="text-align:center; color: var(--text-muted); padding: 32px 0;">No subscriptions yet. Click "+ Add subscription" to create one.</td></tr>`;
      return;
    }

    // Order in Subscriptions view matches PPT (unpaid/due soon first or insertion order; keep consistent clean order)
    const ordered = [...bills].sort((a, b) => {
      if (a.paid !== b.paid) return a.paid ? 1 : -1;
      return a.dueDate.localeCompare(b.dueDate);
    });

    tbody.innerHTML = ordered.map(sub => {
      const st = sub.getStatus();
      return `
        <tr>
          <td>
            <div class="item-title">${escapeHtml(sub.name)}</div>
            <div class="item-meta">${escapeHtml(sub.cycle)}</div>
          </td>
          <td>${formatRs(sub.amount)}</td>
          <td>${formatShortDate(sub.dueDate)}</td>
          <td><span class="status-pill ${st.pillClass}">${st.label}</span></td>
          <td>
            <div class="row-actions">
              <button type="button" class="btn btn-sm btn-outline-violet js-edit-sub" data-id="${sub.id}">Edit</button>
              <button type="button" class="btn btn-sm btn-outline-red js-delete-sub" data-id="${sub.id}">Delete</button>
            </div>
          </td>
        </tr>
      `;
    }).join('');

    tbody.querySelectorAll('.js-edit-sub').forEach(btn => {
      btn.addEventListener('click', () => openSubscriptionModal(btn.getAttribute('data-id')));
    });

    tbody.querySelectorAll('.js-delete-sub').forEach(btn => {
      btn.addEventListener('click', () => {
        const id = btn.getAttribute('data-id');
        const target = billManager.getBillById(id);
        subManager.delete(id);
        if (target && target.dbSubscriptionId) {
          BackendApi.deleteSubscription(target.dbSubscriptionId, state.activeUserId).catch(() => {});
        }
        showToast('Subscription deleted', target ? `${target.name} removed.` : 'Subscription removed.', 'red');
        renderAll();
      });
    });
  }

  function buildEmailPreviewHtml(bill) {
    const user = auth.getCurrentUser();
    if (!bill) {
      return `
        <div class="email-mockup-header">Billevo reminder</div>
        <div class="email-mockup-body">
          <p>Hi ${escapeHtml(user.getFirstName())},</p>
          <p>Add a subscription or select a bill to preview your reminder email.</p>
          <p class="email-mockup-signoff">Sent by Billevo</p>
        </div>
      `;
    }

    const days = bill.getDaysUntil();
    const dueStr = formatShortDate(bill.dueDate);
    let timingText = `is due in <strong>${days} day${days === 1 ? '' : 's'}</strong> (${dueStr})`;
    if (bill.paid) {
      timingText = `was <strong>paid on ${formatShortDate(bill.paidDate || bill.dueDate)}</strong>`;
    } else if (days === 0) {
      timingText = `is <strong>due today</strong> (${dueStr})`;
    } else if (days < 0) {
      timingText = `was <strong>due on ${dueStr}</strong> and is overdue`;
    }

    return `
      <div class="email-mockup-header">Billevo reminder</div>
      <div class="email-mockup-body">
        <p>Hi ${escapeHtml(user.getFirstName())},</p>
        <p>
          Your <strong>${escapeHtml(bill.name)}</strong> bill of <strong>${formatRs(bill.amount)}</strong> ${timingText}.<br>
          ${bill.paid ? 'Thank you for keeping your bills up to date.' : 'Please pay it on time to avoid late charges.'}
        </p>
        <p class="email-mockup-signoff">Sent by Billevo</p>
      </div>
    `;
  }

  function renderRemindersAndEmail() {
    const selectedBill = billManager.getBillById(state.selectedBillId) || billManager.getNextUnpaidBill();
    const upcomingReminders = billManager.getUpcomingReminders();

    // Dashboard Upcoming Reminders list (if present)
    const dashRemEl = document.getElementById('dash-reminders-list');
    if (dashRemEl) {
      if (!upcomingReminders.length) {
        dashRemEl.innerHTML = `<p style="color: var(--text-muted); font-size: 0.88rem;">All bills are paid — no upcoming reminders.</p>`;
      } else {
        dashRemEl.innerHTML = upcomingReminders.map(r => `
          <div class="reminder-item js-preview-bill" data-bill-id="${r.billId}">
            <div>
              <div class="reminder-name">${escapeHtml(r.billName)}</div>
              <div class="reminder-offset">${escapeHtml(r.offsetLabel)}</div>
            </div>
            <span class="reminder-date">${formatShortDate(r.dateISO)}</span>
          </div>
        `).join('');
      }

      dashRemEl.querySelectorAll('.js-preview-bill').forEach(item => {
        item.addEventListener('click', () => {
          state.selectedBillId = item.getAttribute('data-bill-id');
          renderBillsTables();
          renderRemindersAndEmail();
        });
      });
    }

    // Bills Page Reminder Schedule (if present)
    const billsSchedEl = document.getElementById('bills-reminder-schedule');
    if (billsSchedEl) {
      const selectedReminders = billManager.getRemindersForBill(selectedBill);
      if (!selectedReminders.length) {
        billsSchedEl.innerHTML = `<p style="color: var(--text-muted); font-size: 0.88rem;">Select a bill to see its reminder dates.</p>`;
      } else {
        billsSchedEl.innerHTML = selectedReminders.map(r => `
          <div class="reminder-item">
            <div>
              <div class="reminder-name">${escapeHtml(r.billName)}</div>
              <div class="reminder-offset">${escapeHtml(r.offsetLabel)}</div>
            </div>
            <span class="reminder-date">${formatShortDate(r.dateISO)}</span>
          </div>
        `).join('');
      }
    }

    // Email preview (if present)
    const dashEmailEl = document.getElementById('dash-email-preview');
    if (dashEmailEl) dashEmailEl.innerHTML = buildEmailPreviewHtml(selectedBill);
  }

  function renderExpensesSplit() {
    const items = expenseManager.getSpendBreakdown();
    const container = document.getElementById('expenses-split-list');

    if (!items.length) {
      container.innerHTML = `<p style="color: var(--text-muted); font-size: 0.9rem;">No expenses tracked yet.</p>`;
      return;
    }

    container.innerHTML = items.map(item => `
      <div class="spend-split-row">
        <span class="spend-split-name">${escapeHtml(item.name)}</span>
        <div class="progress-track">
          <div class="progress-fill fill-gradient" style="width: ${item.sharePercent}%;"></div>
        </div>
        <span class="spend-split-amount">${formatRs(item.amount)}</span>
      </div>
    `).join('');
  }

  function renderCharts() {
    const series = expenseManager.getMonthlySeries();
    const summary = expenseManager.getMonthlySummary();
    const yearlyTotal = expenseManager.getYearlyTotal();
    const bills = billManager.getBills('all');

    const onSelect = monthKey => {
      state.selectedChartMonth = monthKey;
      renderCharts();
    };

    renderBudgetDonutChart({
      containerEl: document.getElementById('dash-budget-donut'),
      summary
    });

    renderBillsChart({
      containerEl: document.getElementById('dash-bills-chart'),
      bills
    });

    renderSpendingChart({
      containerEl: document.getElementById('dash-spending-chart'),
      summaryEl: document.getElementById('dash-chart-summary'),
      series,
      budgetLimit: summary.budgetLimit,
      yearlyTotal,
      selectedKey: state.selectedChartMonth,
      onSelectMonth: onSelect,
      showYearlyTotal: false
    });

    renderSpendingChart({
      containerEl: document.getElementById('reports-spending-chart'),
      summaryEl: document.getElementById('reports-chart-summary'),
      series,
      budgetLimit: summary.budgetLimit,
      yearlyTotal,
      selectedKey: state.selectedChartMonth,
      onSelectMonth: onSelect,
      showYearlyTotal: true
    });
  }

  function renderSavedReports() {
    const reports = reportManager.getSavedReports();
    const container = document.getElementById('saved-reports-container');
    const countEl = document.getElementById('saved-reports-count');

    countEl.textContent = reports.length ? `${reports.length} saved` : '';

    if (!reports.length) {
      container.innerHTML = `<p class="empty-state-text">No saved reports yet.</p>`;
      return;
    }

    container.innerHTML = reports.map(rep => `
      <div class="saved-report-item">
        <div>
          <div class="saved-report-title">${escapeHtml(rep.title)}</div>
          <div class="saved-report-meta">${formatRs(rep.totalAmount)} · ${rep.percentUsed}% of budget · ${escapeHtml(rep.createdAt)}</div>
        </div>
        <div class="saved-report-actions">
          <button type="button" class="btn btn-sm btn-outline-violet js-view-report" data-id="${rep.id}">View</button>
          <button type="button" class="btn btn-sm btn-outline-red js-del-report" data-id="${rep.id}">Delete</button>
        </div>
      </div>
    `).join('');

    container.querySelectorAll('.js-view-report').forEach(btn => {
      btn.addEventListener('click', () => openReportModal(btn.getAttribute('data-id')));
    });

    container.querySelectorAll('.js-del-report').forEach(btn => {
      btn.addEventListener('click', () => {
        reportManager.deleteReport(btn.getAttribute('data-id'));
        renderSavedReports();
        showToast('Report deleted', 'Saved report removed.', 'red');
      });
    });
  }

  /* ========================================================================
     Modals: Add/Edit Subscription & Report Detail
     ======================================================================== */
  function openSubscriptionModal(editId = null) {
    const overlay = document.getElementById('sub-modal-overlay');
    const titleEl = document.getElementById('sub-modal-title');
    const submitBtn = document.getElementById('sub-modal-submit');
    const idInput = document.getElementById('sub-edit-id');
    const nameInput = document.getElementById('sub-name');
    const amountInput = document.getElementById('sub-amount');
    const cycleInput = document.getElementById('sub-cycle');
    const dateInput = document.getElementById('sub-due-date');

    if (editId) {
      const bill = billManager.getBillById(editId);
      if (!bill) return;
      titleEl.textContent = 'Edit subscription';
      submitBtn.textContent = 'Update subscription';
      idInput.value = bill.id;
      nameInput.value = bill.name;
      amountInput.value = bill.amount;
      cycleInput.value = bill.cycle;
      dateInput.value = bill.dueDate;
    } else {
      titleEl.textContent = 'Add subscription';
      submitBtn.textContent = 'Save subscription';
      idInput.value = '';
      nameInput.value = '';
      amountInput.value = '';
      cycleInput.value = 'Monthly';
      dateInput.value = REFERENCE_TODAY;
    }

    overlay.classList.remove('hidden');
    nameInput.focus();
  }

  function showBudgetAlertModal(message) {
    const overlay = document.getElementById('budget-alert-overlay');
    const msgEl = document.getElementById('budget-alert-message');
    if (msgEl) msgEl.textContent = message;
    if (overlay) overlay.classList.remove('hidden');
  }

  function closeBudgetAlertModal() {
    const overlay = document.getElementById('budget-alert-overlay');
    if (overlay) overlay.classList.add('hidden');
  }

  function closeSubscriptionModal() {
    document.getElementById('sub-modal-overlay').classList.add('hidden');
  }

  function openExpenseModal() {
    const overlay = document.getElementById('exp-modal-overlay');
    const amountInput = document.getElementById('exp-amount');
    const periodInput = document.getElementById('exp-period');
    const methodInput = document.getElementById('exp-payment-method');

    amountInput.value = '';
    periodInput.value = 'Monthly';
    methodInput.value = 'Cash';

    overlay.classList.remove('hidden');
    amountInput.focus();
  }

  function closeExpenseModal() {
    document.getElementById('exp-modal-overlay').classList.add('hidden');
  }

  function openReportModal(reportId) {
    const report = reportManager.getSavedReports().find(r => r.id === reportId);
    if (!report) return;
    state.activeReportId = reportId;

    document.getElementById('report-modal-title').textContent = report.title;
    const rowsHtml = report.items.map(it => `
      <div style="display:flex; justify-content:space-between; padding:6px 0; border-bottom:1px solid var(--border-subtle);">
        <span>${escapeHtml(it.name)} <small style="color:var(--text-muted);">(${escapeHtml(it.dueDate)})</small></span>
        <span>${formatRs(it.amount)} · <strong>${escapeHtml(it.status)}</strong></span>
      </div>
    `).join('');

    document.getElementById('report-modal-body').innerHTML = `
      <div class="report-summary-grid">
        <div class="report-stat-box">
          <small>Period</small>
          <strong>${escapeHtml(report.period)}</strong>
        </div>
        <div class="report-stat-box">
          <small>Total Spending</small>
          <strong class="text-mint">${formatRs(report.totalAmount)}</strong>
        </div>
        <div class="report-stat-box">
          <small>Monthly Budget</small>
          <strong>${formatRs(report.budgetLimit)} (${report.percentUsed}%)</strong>
        </div>
        <div class="report-stat-box">
          <small>Bills Snapshot</small>
          <strong>${report.paidCount} paid · ${report.unpaidCount} unpaid</strong>
        </div>
      </div>
      <div>${rowsHtml}</div>
    `;

    document.getElementById('report-modal-overlay').classList.remove('hidden');
  }

  function closeReportModal() {
    document.getElementById('report-modal-overlay').classList.add('hidden');
  }

  /* ========================================================================
     Event Binding
     ======================================================================== */
  function bindEvents() {
    // Theme toggles
    ['theme-toggle-auth', 'theme-toggle-verify', 'theme-toggle-nav'].forEach(id => {
      const btn = document.getElementById(id);
      if (btn) btn.addEventListener('click', toggleTheme);
    });

    // Auth panel switching
    document.getElementById('go-to-signup').addEventListener('click', () => showAuthScreen('signup'));
    document.getElementById('go-to-forgot').addEventListener('click', () => showAuthScreen('forgot'));
    document.getElementById('go-to-login-from-signup').addEventListener('click', () => showAuthScreen('login'));
    document.getElementById('go-to-login-from-forgot').addEventListener('click', () => showAuthScreen('login'));
    const backFromResetBtn = document.getElementById('go-to-login-from-reset');
    if (backFromResetBtn) {
      backFromResetBtn.addEventListener('click', () => {
        auth.logout();
        showAuthScreen('login');
      });
    }

    let pendingResetEmail = '';

    async function withBusyButton(btn, busyText, fn) {
      if (!btn) return fn();
      const originalText = btn.textContent;
      btn.disabled = true;
      btn.textContent = busyText;
      try {
        return await fn();
      } finally {
        btn.disabled = false;
        btn.textContent = originalText;
      }
    }

    // Login Form -> validates password (if registered), sends OTP to Gmail, goes to Verification
    document.getElementById('form-login').addEventListener('submit', async e => {
      e.preventDefault();
      const email = document.getElementById('login-email').value.trim();
      const password = document.getElementById('login-password').value;
      if (!email || !password) {
        showToast('Missing details', 'Please enter your email and password.', 'amber');
        return;
      }

      const credCheck = auth.validateLoginCredentials(email, password);
      if (!credCheck.ok) {
        showToast('Login failed', credCheck.error, 'red');
        return;
      }

      const submitBtn = e.currentTarget.querySelector('button[type="submit"]');
      await withBusyButton(submitBtn, 'Sending OTP...', async () => {
        const res = await emailVerify.sendCode(email, 'LoginVerification');
        if (!res.ok) {
          showToast('OTP failed', res.error, 'red');
          return;
        }
        const user = auth.login(email, password);
        if (!user) {
          showToast('Login failed', 'Invalid email or password.', 'red');
          return;
        }
        BackendApi.login(email, password).then(apiRes => {
          if (apiRes && apiRes.ok && apiRes.user && apiRes.user.userId) {
            db.data.session.dbUserId = apiRes.user.userId;
            state.activeUserId = apiRes.user.userId;
            db.save();
            syncFromBackend();
          }
        }).catch(() => {});
        showToast('OTP sent', `6-digit login code sent to ${user.email}. Check your Gmail.`, 'mint');
        showVerifyScreen(user.email, 'LoginVerification');
      });
    });

    // Signup Form -> validates details & uniqueness, sends real OTP to Gmail, goes to Email Verification
    document.getElementById('form-signup').addEventListener('submit', async e => {
      e.preventDefault();
      const name = document.getElementById('signup-name').value.trim();
      const email = document.getElementById('signup-email').value.trim();
      const password = document.getElementById('signup-password').value;

      const signupCheck = auth.validateSignup(name, email, password);
      if (!signupCheck.ok) {
        showToast('Cannot create account', signupCheck.error, 'red');
        return;
      }

      const submitBtn = e.currentTarget.querySelector('button[type="submit"]');
      await withBusyButton(submitBtn, 'Sending OTP...', async () => {
        const res = await emailVerify.sendCode(email, 'AccountVerification');
        if (!res.ok) {
          showToast('OTP failed', res.error, 'red');
          return;
        }
        const user = auth.signup(name, email, password);
        if (!user) {
          showToast('Cannot create account', 'An account with this email already exists.', 'red');
          return;
        }
        BackendApi.signup(name, email, password).then(apiRes => {
          if (apiRes && apiRes.ok && apiRes.userId) {
            db.data.session.dbUserId = apiRes.userId;
            state.activeUserId = apiRes.userId;
            db.save();
          }
        }).catch(() => {});
        showToast('OTP sent', `6-digit code sent to ${user.email}. Check your Gmail.`, 'mint');
        showVerifyScreen(user.email, 'AccountVerification');
      });
    });

    // Forgot Password Form -> checks registered account, sends real OTP to Gmail, goes to Email Verification
    document.getElementById('form-forgot').addEventListener('submit', async e => {
      e.preventDefault();
      const email = document.getElementById('forgot-email').value.trim();

      const resetCheck = auth.validatePasswordResetEmail(email);
      if (!resetCheck.ok) {
        showToast('Cannot reset password', resetCheck.error, 'red');
        return;
      }

      const submitBtn = e.currentTarget.querySelector('button[type="submit"]');
      await withBusyButton(submitBtn, 'Sending code...', async () => {
        const res = await emailVerify.sendCode(email, 'PasswordReset');
        if (!res.ok) {
          showToast('OTP failed', res.error, 'red');
          return;
        }
        const target = auth.requestPasswordReset(email);
        if (!target) {
          showToast('Cannot reset password', 'No account found with this email.', 'red');
          return;
        }
        showToast('Reset code sent', `6-digit code sent to ${target}. Check your Gmail.`, 'mint');
        showVerifyScreen(target, 'PasswordReset');
      });
    });

    // 6-Digit OTP Auto-advance, Backspace & Paste
    const otpBoxes = Array.from(document.querySelectorAll('#otp-grid .otp-box'));
    otpBoxes.forEach((box, idx) => {
      box.addEventListener('input', () => {
        const digit = box.value.replace(/\D/g, '');
        box.value = digit.slice(-1);
        if (box.value && idx < otpBoxes.length - 1) {
          otpBoxes[idx + 1].focus();
        }
      });

      box.addEventListener('keydown', e => {
        if (e.key === 'Backspace' && !box.value && idx > 0) {
          otpBoxes[idx - 1].focus();
        }
      });

      box.addEventListener('paste', e => {
        const pasted = (e.clipboardData || window.clipboardData).getData('text').replace(/\D/g, '');
        if (!pasted) return;
        e.preventDefault();
        pasted.slice(0, 6).split('').forEach((ch, i) => {
          if (otpBoxes[i]) otpBoxes[i].value = ch;
        });
        const focusIdx = Math.min(pasted.length, 5);
        otpBoxes[focusIdx].focus();
      });
    });

    document.getElementById('form-verify').addEventListener('submit', async e => {
      e.preventDefault();
      const code = otpBoxes.map(b => b.value).join('');
      const submitBtn = e.currentTarget.querySelector('button[type="submit"]');
      const purpose = emailVerify.getPurpose();
      const targetEmail = emailVerify.getTargetEmail();

      await withBusyButton(submitBtn, 'Verifying...', async () => {
        const res = await emailVerify.verifyCode(code, purpose);
        if (!res.ok) {
          const grid = document.getElementById('otp-grid');
          grid.classList.remove('shake');
          void grid.offsetWidth;
          grid.classList.add('shake');
          showToast('Invalid OTP', res.error || 'Please enter the exact 6-digit code from Gmail.', 'red');
          const firstEmpty = otpBoxes.find(b => !b.value) || otpBoxes[0];
          firstEmpty.focus();
          return;
        }

        if (purpose === 'PasswordReset') {
          pendingResetEmail = targetEmail;
          auth.logout();
          const resetEmailEl = document.getElementById('reset-target-email');
          if (resetEmailEl) resetEmailEl.textContent = pendingResetEmail;
          const newPassEl = document.getElementById('reset-new-password');
          const confirmPassEl = document.getElementById('reset-confirm-password');
          if (newPassEl) newPassEl.value = '';
          if (confirmPassEl) confirmPassEl.value = '';
          showToast('OTP verified', 'Please set your new password.', 'mint');
          showAuthScreen('reset');
          if (newPassEl) newPassEl.focus();
          return;
        }

        showToast('Email verified', 'Access granted!', 'mint');
        enterApp({ showTourIfNeeded: true });
      });
    });

    const resetPasswordForm = document.getElementById('form-reset-password');
    if (resetPasswordForm) {
      resetPasswordForm.addEventListener('submit', e => {
        e.preventDefault();
        const newPassword = document.getElementById('reset-new-password').value;
        const confirmPassword = document.getElementById('reset-confirm-password').value;

        if (!newPassword || newPassword.length < 4) {
          showToast('Weak password', 'New password must be at least 4 characters.', 'amber');
          return;
        }
        if (newPassword !== confirmPassword) {
          showToast('Passwords do not match', 'Please make sure both passwords match.', 'red');
          return;
        }
        if (!pendingResetEmail) {
          showAuthScreen('forgot');
          return;
        }

        const updatedEmail = pendingResetEmail;
        auth.resetPassword(updatedEmail, newPassword);
        pendingResetEmail = '';

        const loginEmailEl = document.getElementById('login-email');
        const loginPassEl = document.getElementById('login-password');
        if (loginEmailEl) loginEmailEl.value = updatedEmail;
        if (loginPassEl) loginPassEl.value = '';

        showToast('Password updated', 'Your password has been reset. Please log in.', 'mint');
        showAuthScreen('login');
      });
    }

    document.getElementById('btn-resend-code').addEventListener('click', async e => {
      const btn = e.currentTarget;
      const targetEmail = emailVerify.getTargetEmail();
      if (!targetEmail) {
        showAuthScreen('login');
        return;
      }

      await withBusyButton(btn, 'Sending...', async () => {
        const res = await emailVerify.sendCode(targetEmail, emailVerify.getPurpose());
        if (!res.ok) {
          showToast('Resend failed', res.error, 'red');
          return;
        }
        otpBoxes.forEach(b => { b.value = ''; });
        if (otpBoxes[0]) otpBoxes[0].focus();
        showToast('Code resent', `A new 6-digit code was sent to ${targetEmail}.`, 'mint');
      });
    });

    const backToLoginBtn = document.getElementById('btn-back-to-login');
    if (backToLoginBtn) {
      backToLoginBtn.addEventListener('click', () => {
        auth.logout();
        showAuthScreen('login');
      });
    }

    // Welcome Screens Modal
    document.getElementById('btn-welcome-next').addEventListener('click', () => {
      if (state.welcomeSlide < WELCOME_SLIDES.length - 1) {
        state.welcomeSlide += 1;
        renderWelcomeSlide();
      } else {
        auth.completeOnboarding();
        hideWelcomeModal();
        navigateTo('home');
      }
    });

    document.getElementById('btn-welcome-skip').addEventListener('click', () => {
      auth.completeOnboarding();
      hideWelcomeModal();
      navigateTo('home');
    });

    document.querySelectorAll('#welcome-dots .dot').forEach(dot => {
      dot.addEventListener('click', () => {
        state.welcomeSlide = Number(dot.getAttribute('data-slide'));
        renderWelcomeSlide();
      });
    });

    // Navbar & Page links
    document.querySelectorAll('[data-page]').forEach(link => {
      link.addEventListener('click', e => {
        e.preventDefault();
        navigateTo(link.getAttribute('data-page'));
      });
    });

    document.querySelectorAll('[data-nav]').forEach(link => {
      link.addEventListener('click', e => {
        e.preventDefault();
        navigateTo(link.getAttribute('data-nav'));
      });
    });

    document.querySelectorAll('[data-goto]').forEach(btn => {
      btn.addEventListener('click', e => {
        e.preventDefault();
        const target = btn.getAttribute('data-goto');
        const focusTarget = btn.getAttribute('data-focus');
        navigateTo(target);
        if (focusTarget === 'budget') {
          setTimeout(() => {
            const input = document.getElementById('exp-budget-input');
            if (input) input.focus();
          }, 180);
        }
      });
    });

    // Mobile nav toggle
    document.getElementById('mobile-menu-btn').addEventListener('click', () => {
      document.getElementById('main-nav-links').classList.toggle('open');
    });

    // User Avatar Dropdown
    const avatarBtn = document.getElementById('user-avatar-btn');
    const dropdown = document.getElementById('user-dropdown');
    avatarBtn.addEventListener('click', e => {
      e.stopPropagation();
      const open = dropdown.classList.toggle('hidden');
      avatarBtn.setAttribute('aria-expanded', String(!open));
    });

    document.addEventListener('click', e => {
      if (!dropdown.contains(e.target) && e.target !== avatarBtn) {
        dropdown.classList.add('hidden');
        avatarBtn.setAttribute('aria-expanded', 'false');
      }
    });

    document.getElementById('btn-logout').addEventListener('click', () => {
      dropdown.classList.add('hidden');
      auth.logout();
      showAuthScreen('login');
    });

    // Segmented Filter Tabs (Dashboard & Bills)
    document.querySelectorAll('.segmented-tabs').forEach(group => {
      const groupName = group.getAttribute('data-filter-group');
      group.querySelectorAll('.seg-tab').forEach(tab => {
        tab.addEventListener('click', () => {
          group.querySelectorAll('.seg-tab').forEach(t => t.classList.remove('active'));
          tab.classList.add('active');
          const filter = tab.getAttribute('data-filter');
          if (groupName === 'dashboard') {
            state.dashFilter = filter;
          } else if (groupName === 'bills') {
            state.billsFilter = filter;
          }
          renderBillsTables();
        });
      });
    });

    // Bills Search & Cycle Filter
    const billsSearchInput = document.getElementById('bills-search-input');
    if (billsSearchInput) {
      billsSearchInput.addEventListener('input', e => {
        state.billsSearch = e.target.value;
        renderBillsTables();
      });
    }

    const billsCycleFilter = document.getElementById('bills-cycle-filter');
    if (billsCycleFilter) {
      billsCycleFilter.addEventListener('change', e => {
        state.billsCycle = e.target.value;
        renderBillsTables();
      });
    }

    // Budget Sliders & Numeric Inputs (Synced across Dashboard & Expenses)
    const handleBudgetChange = val => {
      expenseManager.setBudgetLimit(val);
      BackendApi.setMonthlyBudget(state.activeUserId, Number(val) || 0).catch(() => {});
      renderHome();
      renderKPIs();
      renderBudgetWidgets();
      renderCharts();
    };

    ['dash-budget-slider', 'exp-budget-slider'].forEach(id => {
      const el = document.getElementById(id);
      if (el) el.addEventListener('input', e => handleBudgetChange(e.target.value));
    });

    ['dash-budget-input', 'exp-budget-input'].forEach(id => {
      const el = document.getElementById(id);
      if (el) {
        el.addEventListener('input', e => {
          const val = Number(e.target.value);
          if (val >= 500) handleBudgetChange(val);
        });
      }
    });

    // Add Subscription buttons
    ['home-btn-add-sub', 'dash-btn-add-sub', 'subs-btn-add-sub'].forEach(id => {
      const btn = document.getElementById(id);
      if (btn) btn.addEventListener('click', () => openSubscriptionModal(null));
    });

    // Subscription Modal controls
    document.getElementById('sub-modal-close').addEventListener('click', closeSubscriptionModal);
    document.getElementById('sub-modal-cancel').addEventListener('click', closeSubscriptionModal);
    document.getElementById('sub-modal-overlay').addEventListener('click', e => {
      if (e.target.id === 'sub-modal-overlay') closeSubscriptionModal();
    });

    // Centered Budget Alert Modal controls
    const budgetAlertOk = document.getElementById('budget-alert-ok');
    if (budgetAlertOk) budgetAlertOk.addEventListener('click', closeBudgetAlertModal);
    const budgetAlertOverlay = document.getElementById('budget-alert-overlay');
    if (budgetAlertOverlay) {
      budgetAlertOverlay.addEventListener('click', e => {
        if (e.target.id === 'budget-alert-overlay') closeBudgetAlertModal();
      });
    }

    document.getElementById('form-subscription').addEventListener('submit', e => {
      e.preventDefault();
      const editId = document.getElementById('sub-edit-id').value;
      const name = document.getElementById('sub-name').value.trim();
      const amount = Number(document.getElementById('sub-amount').value);
      const cycle = document.getElementById('sub-cycle').value;
      const dueDate = document.getElementById('sub-due-date').value;
      const existingBill = editId ? billManager.getBillById(editId) : null;
      const manualStatus = existingBill && existingBill.paid ? 'paid' : 'auto';

      if (!name || !amount || amount <= 0 || !dueDate) {
        showToast('Invalid details', 'Please fill in service name, amount and due date.', 'amber');
        return;
      }

      // Check monthly budget before adding or increasing a subscription
      const summary = expenseManager.getMonthlySummary();
      if (summary.budgetLimit > 0) {
        const previousAmount = existingBill ? existingBill.amount : 0;
        const projectedTotal = summary.totalThisMonth - previousAmount + amount;
        if (projectedTotal > summary.budgetLimit) {
          const available = Math.max(0, summary.budgetLimit - (summary.totalThisMonth - previousAmount));
          showBudgetAlertModal(
            `Not enough budget! You need ${formatRs(amount)} for ${name}, but only ${formatRs(available)} is left out of your ${formatRs(summary.budgetLimit)} monthly budget.`
          );
          return;
        }
      }

      if (editId) {
        subManager.update(editId, { name, amount, cycle, dueDate, manualStatus });
        if (existingBill && existingBill.dbSubscriptionId) {
          BackendApi.updateSubscription(existingBill.dbSubscriptionId, {
            userId: state.activeUserId,
            name,
            amount,
            billingCycle: cycle,
            dueDate,
            status: existingBill.paid ? 'Paid' : 'Active'
          }).catch(() => {});
        }
        showToast('Subscription updated', `${name} updated to ${formatRs(amount)}.`, 'mint');
      } else {
        const created = subManager.add({ name, amount, cycle, dueDate, manualStatus });
        state.selectedBillId = created.id;
        resolveActiveUserId().then(userId =>
          BackendApi.createSubscription({
            userId,
            name,
            amount,
            billingCycle: cycle,
            dueDate,
            status: 'Active'
          })
        ).then(res => {
          if (res && res.ok) {
            const record = db.data.subscriptions.find(s => s.id === created.id);
            if (record) {
              record.dbSubscriptionId = res.subscriptionId;
              record.dbBillId = res.billId;
              db.save();
            }
          } else if (res && res.error) {
            showToast('DB sync warning', res.error, 'amber');
          }
        }).catch(() => {});
        showToast('Subscription added', `${name} (${formatRs(amount)}) added.`, 'mint');
      }

      closeSubscriptionModal();
      renderAll();
    });

    // Add Expense button & Modal controls
    const addExpBtn = document.getElementById('exp-btn-add-expense');
    if (addExpBtn) addExpBtn.addEventListener('click', openExpenseModal);

    document.getElementById('exp-modal-close').addEventListener('click', closeExpenseModal);
    document.getElementById('exp-modal-cancel').addEventListener('click', closeExpenseModal);
    document.getElementById('exp-modal-overlay').addEventListener('click', e => {
      if (e.target.id === 'exp-modal-overlay') closeExpenseModal();
    });

    document.getElementById('form-expense').addEventListener('submit', e => {
      e.preventDefault();
      const amount = Number(document.getElementById('exp-amount').value);
      const period = document.getElementById('exp-period').value;
      const paymentMethod = document.getElementById('exp-payment-method').value;

      if (!amount || amount <= 0) {
        showToast('Invalid details', 'Please enter a valid budget amount in Rs.', 'amber');
        return;
      }

      const budget = expenseManager.setBudgetLimit(amount, { period, paymentMethod });
      BackendApi.setMonthlyBudget(state.activeUserId, budget.monthlyLimit).catch(() => {});
      showToast('Budget updated', `Monthly budget set to ${formatRs(budget.monthlyLimit)} (${period} · ${paymentMethod}).`, 'mint');
      closeExpenseModal();
      renderAll();
    });

    // Reports Save buttons
    document.getElementById('btn-save-monthly-report').addEventListener('click', () => {
      const rep = reportManager.saveReport('monthly');
      BackendApi.getMonthlyReport(state.activeUserId).then(apiRes => {
        if (apiRes && apiRes.ok && apiRes.report) {
          rep.backendReportText = apiRes.report;
          db.save();
        }
      }).catch(() => {});
      renderSavedReports();
      showToast('Monthly report saved', `${rep.title} (${formatRs(rep.totalAmount)}) saved.`, 'mint');
    });

    // Report Modal controls
    document.getElementById('report-modal-close').addEventListener('click', closeReportModal);
    document.getElementById('report-modal-done').addEventListener('click', closeReportModal);
    document.getElementById('report-modal-overlay').addEventListener('click', e => {
      if (e.target.id === 'report-modal-overlay') closeReportModal();
    });

    document.getElementById('report-modal-download').addEventListener('click', () => {
      const report = reportManager.getSavedReports().find(r => r.id === state.activeReportId);
      if (!report) return;
      const rows = (report.items || []).map(item => `
        <tr>
          <td>${escapeHtml(item.name)}</td>
          <td>${formatRs(item.amount)}</td>
          <td>${escapeHtml(item.dueDate)}</td>
          <td>${escapeHtml(item.status)}</td>
        </tr>
      `).join('');

      const printWin = window.open('', '_blank', 'width=800,height=650');
      if (!printWin) {
        showToast('Popup blocked', 'Please allow popups to download/print the PDF report.', 'amber');
        return;
      }
      printWin.document.write(`
        <!DOCTYPE html>
        <html>
        <head>
          <title>${escapeHtml(report.title)}</title>
          <style>
            body { font-family: Arial, sans-serif; padding: 32px; color: #161030; }
            h1 { margin: 0 0 6px; color: #4C1D95; }
            .meta { color: #666; margin-bottom: 24px; font-size: 13px; }
            .summary { display: flex; gap: 16px; margin-bottom: 24px; }
            .card { border: 1px solid #ddd; border-radius: 8px; padding: 12px 16px; flex: 1; }
            .card span { display: block; font-size: 12px; color: #666; }
            .card strong { font-size: 18px; }
            table { width: 100%; border-collapse: collapse; margin-top: 12px; }
            th, td { border-bottom: 1px solid #e5e7eb; text-align: left; padding: 10px 8px; font-size: 14px; }
            th { background: #f3f0ff; color: #4C1D95; }
          </style>
        </head>
        <body>
          <h1>Billevo — ${escapeHtml(report.title)}</h1>
          <div class="meta">Period: ${escapeHtml(report.period)} &middot; Generated: ${escapeHtml(report.createdAt)}</div>
          <div class="summary">
            <div class="card"><span>Total Amount</span><strong>${formatRs(report.totalAmount)}</strong></div>
            <div class="card"><span>Budget Limit</span><strong>${formatRs(report.budgetLimit)}</strong></div>
            <div class="card"><span>Paid / Unpaid</span><strong>${report.paidCount} / ${report.unpaidCount}</strong></div>
          </div>
          <table>
            <thead>
              <tr><th>Service</th><th>Amount</th><th>Due Date</th><th>Status</th></tr>
            </thead>
            <tbody>${rows || '<tr><td colspan="4">No items in this report.</td></tr>'}</tbody>
          </table>
          <script>window.onload = () => { window.print(); };<\/script>
        </body>
        </html>
      `);
      printWin.document.close();
    });

    // Home Contact Us Form
    const contactForm = document.getElementById('form-contact');
    if (contactForm) {
      contactForm.addEventListener('submit', e => {
        e.preventDefault();
        const name = document.getElementById('contact-name').value.trim();
        const email = document.getElementById('contact-email').value.trim();
        const message = document.getElementById('contact-message').value.trim();
        if (!name || !email || !message) {
          showToast('Incomplete message', 'Please enter your name, email, and message.', 'amber');
          return;
        }
        contactForm.reset();
        showToast('Message sent', `Thanks ${name}! We will reply to ${email} soon.`, 'mint');
      });
    }
  }

  /* ========================================================================
     Bootstrap
     ======================================================================== */
  function init() {
    applyTheme(db.data.theme || 'dark');
    bindEvents();

    const user = auth.getCurrentUser();
    const pendingEmail = emailVerify.getTargetEmail();
    if (!db.data.session.loggedIn) {
      showAuthScreen('login');
    } else if (!user.verified) {
      if (!pendingEmail) {
        auth.logout();
        showAuthScreen('login');
      } else {
        showVerifyScreen(pendingEmail, emailVerify.getPurpose());
      }
    } else {
      enterApp({ showTourIfNeeded: !user.onboarded });
    }

    syncFromBackend();
  }

  document.addEventListener('DOMContentLoaded', init);
})();
