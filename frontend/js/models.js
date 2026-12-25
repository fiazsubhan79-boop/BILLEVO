/**
 * Billevo — OOP Domain Models & LocalStorage Database Layer
 * Mirrors Slide 14 architecture:
 * - Authentication: User, Authentication, EmailVerification
 * - Subscription management: Subscription, SubscriptionManager
 * - Bills and reminders: Bill, Payment, Reminder, BillManager
 * - Expense and budget: Budget, ExpenseManager
 * - Reports: ReportManager
 */

const STORAGE_KEY = 'billevo_db_v2';
const REFERENCE_TODAY = getLocalTodayISO(); // Anchored to current real date

const MONTH_NAMES = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];

function parseISODate(iso) {
  const [y, m, d] = iso.split('-').map(Number);
  return new Date(y, m - 1, d);
}

function formatShortDate(iso) {
  if (!iso) return '—';
  const dt = parseISODate(iso);
  return `${dt.getDate()} ${MONTH_NAMES[dt.getMonth()]}`;
}

function addDaysISO(iso, deltaDays) {
  const dt = parseISODate(iso);
  dt.setDate(dt.getDate() + deltaDays);
  const y = dt.getFullYear();
  const m = String(dt.getMonth() + 1).padStart(2, '0');
  const d = String(dt.getDate()).padStart(2, '0');
  return `${y}-${m}-${d}`;
}

function diffDays(fromISO, toISO) {
  const a = parseISODate(fromISO);
  const b = parseISODate(toISO);
  return Math.round((b - a) / (1000 * 60 * 60 * 24));
}

function getLocalTodayISO() {
  const now = new Date();
  const y = now.getFullYear();
  const m = String(now.getMonth() + 1).padStart(2, '0');
  const d = String(now.getDate()).padStart(2, '0');
  return `${y}-${m}-${d}`;
}

function formatRs(amount) {
  const num = Number(amount) || 0;
  const sign = num < 0 ? '-' : '';
  return `${sign}Rs. ${Math.abs(Math.round(num)).toLocaleString('en-US')}`;
}

/* ==========================================================================
   Domain Classes
   ========================================================================== */

class User {
  constructor({ id, name, email, password, verified = false, accountVerified = true, onboarded = false }) {
    this.id = id;
    this.name = name;
    this.email = email;
    this.password = password;
    this.verified = verified;
    this.accountVerified = accountVerified;
    this.onboarded = onboarded;
  }

  getFirstName() {
    return (this.name || 'User').trim().split(/\s+/)[0];
  }

  getInitial() {
    return (this.name || 'U').trim().charAt(0).toUpperCase();
  }
}

class Subscription {
  constructor({
    id,
    dbSubscriptionId = null,
    dbBillId = null,
    name,
    amount,
    cycle = 'Monthly',
    dueDate,
    paid = false,
    paidDate = null,
    manualStatus = 'auto'
  }) {
    this.id = id;
    this.dbSubscriptionId = dbSubscriptionId;
    this.dbBillId = dbBillId;
    this.name = name;
    this.amount = Number(amount);
    this.cycle = cycle;
    this.dueDate = dueDate;
    this.paid = Boolean(paid);
    this.paidDate = paidDate;
    this.manualStatus = manualStatus;
  }
}

class Bill {
  constructor(subscription) {
    this.id = subscription.id;
    this.dbSubscriptionId = subscription.dbSubscriptionId || null;
    this.dbBillId = subscription.dbBillId || null;
    this.name = subscription.name;
    this.amount = subscription.amount;
    this.cycle = subscription.cycle;
    this.dueDate = subscription.dueDate;
    this.paid = Boolean(subscription.paid);
    this.paidDate = subscription.paidDate || null;
    this.manualStatus = subscription.manualStatus || 'auto';
  }

  getDaysUntil() {
    return diffDays(getLocalTodayISO(), this.dueDate);
  }

  getStatus() {
    if (this.paid) {
      return { key: 'paid', label: 'Paid', pillClass: 'pill-violet' };
    }
    const days = this.getDaysUntil();
    if (days < 0) {
      return { key: 'overdue', label: 'Overdue', pillClass: 'pill-amber' };
    }
    if (days === 0) {
      return { key: 'due_today', label: 'Due today', pillClass: 'pill-amber' };
    }
    if (days <= 2) {
      return { key: 'due_soon', label: 'Due soon', pillClass: 'pill-amber' };
    }
    return { key: 'upcoming', label: 'Upcoming', pillClass: 'pill-violet' };
  }

  getRelativeMeta() {
    if (this.paid) {
      return `${this.cycle} · paid ${formatShortDate(this.paidDate || this.dueDate)}`;
    }
    const days = this.getDaysUntil();
    if (days < 0) {
      const overdueDays = Math.abs(days);
      return `${this.cycle} · ${overdueDays} day${overdueDays === 1 ? '' : 's'} overdue`;
    }
    if (days === 0) {
      return `${this.cycle} · due today`;
    }
    return `${this.cycle} · in ${days} day${days === 1 ? '' : 's'}`;
  }

  getDuePhrase() {
    const days = this.getDaysUntil();
    const short = formatShortDate(this.dueDate);
    if (days < 0) {
      return `Overdue by ${Math.abs(days)} day${Math.abs(days) === 1 ? '' : 's'} (${short})`;
    }
    if (days === 0) {
      return `Due today (${short})`;
    }
    return `Due in ${days} day${days === 1 ? '' : 's'} (${short})`;
  }
}

class Payment {
  constructor({ id, billId, amount, paidAt }) {
    this.id = id;
    this.billId = billId;
    this.amount = amount;
    this.paidAt = paidAt;
  }
}

class Reminder {
  constructor({ billId, billName, offsetLabel, dateISO }) {
    this.billId = billId;
    this.billName = billName;
    this.offsetLabel = offsetLabel;
    this.dateISO = dateISO;
  }
}

class Budget {
  constructor(monthlyLimit = 0) {
    const parsed = Number(monthlyLimit);
    this.monthlyLimit = Number.isFinite(parsed) && parsed >= 0 ? parsed : 0;
  }
}

/* ==========================================================================
   Managers & Database Persistence
   ========================================================================== */

class Database {
  static createSeedData() {
    return {
      theme: 'light',
      session: {
        loggedIn: false,
        pendingVerificationEmail: '',
        pendingVerificationPurpose: 'AccountVerification',
        currentUserId: null,
        dbUserId: null
      },
      users: [],
      budgetLimit: 0,
      subscriptions: [],
      expenses: [],
      payments: [],
      historyMonths: [],
      savedReports: []
    };
  }

  constructor() {
    this.data = this.load();
  }

  load() {
    try {
      const raw = localStorage.getItem(STORAGE_KEY);
      if (!raw) {
        const seed = Database.createSeedData();
        seed.unpaidDefaultMigrated = true;
        localStorage.setItem(STORAGE_KEY, JSON.stringify(seed));
        return seed;
      }
      const parsed = JSON.parse(raw);
      if (!parsed.unpaidDefaultMigrated) {
        if (Array.isArray(parsed.subscriptions)) {
          parsed.subscriptions = parsed.subscriptions.map(s => ({
            ...s,
            paid: false,
            paidDate: null,
            manualStatus: 'auto'
          }));
        }
        parsed.unpaidDefaultMigrated = true;
        localStorage.setItem(STORAGE_KEY, JSON.stringify(parsed));
      }
      return parsed;
    } catch {
      return Database.createSeedData();
    }
  }

  save() {
    try {
      localStorage.setItem(STORAGE_KEY, JSON.stringify(this.data));
    } catch {
      // Ignore quota errors in restricted environments
    }
  }

  reset() {
    this.data = Database.createSeedData();
    this.save();
  }
}

class Authentication {
  constructor(db) {
    this.db = db;
  }

  static isValidEmail(email) {
    return /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test((email || '').trim());
  }

  getCurrentUser() {
    const u = this.db.data.users.find(x => x.id === this.db.data.session.currentUserId);
    if (u) return new User(u);
    if (this.db.data.users.length) return new User(this.db.data.users[0]);
    return new User({ id: 'guest', name: 'User', email: '', password: '', verified: false, accountVerified: false, onboarded: false });
  }

  validateLoginCredentials(email, password) {
    const cleanEmail = (email || '').trim().toLowerCase();
    if (!Authentication.isValidEmail(cleanEmail)) {
      return { ok: false, error: 'Please enter a valid email address.' };
    }
    if (!password) {
      return { ok: false, error: 'Please enter your password.' };
    }
    const userRecord = this.db.data.users.find(u => u.email.toLowerCase() === cleanEmail);
    if (!userRecord || userRecord.accountVerified === false) {
      return { ok: false, error: 'No account found with this email. Please create an account first.' };
    }
    if (userRecord.password !== password) {
      return { ok: false, error: 'Incorrect password. Please enter the exact password you set.' };
    }
    return { ok: true };
  }

  login(email, password) {
    const cleanEmail = (email || '').trim().toLowerCase();
    const userRecord = this.db.data.users.find(u => u.email.toLowerCase() === cleanEmail);
    if (!userRecord || userRecord.accountVerified === false || userRecord.password !== password) {
      return null;
    }

    userRecord.verified = false;
    this.db.data.session.currentUserId = userRecord.id;
    this.db.data.session.pendingVerificationEmail = userRecord.email;
    this.db.data.session.pendingVerificationPurpose = 'LoginVerification';
    this.db.data.session.loggedIn = true;
    this.db.save();
    return new User(userRecord);
  }

  validateSignup(name, email, password) {
    const cleanName = (name || '').trim();
    const cleanEmail = (email || '').trim().toLowerCase();
    if (!cleanName) {
      return { ok: false, error: 'Please enter your full name.' };
    }
    if (!Authentication.isValidEmail(cleanEmail)) {
      return { ok: false, error: 'Please enter a valid email address.' };
    }
    if (!password || password.length < 4) {
      return { ok: false, error: 'Password must be at least 4 characters.' };
    }
    const existing = this.db.data.users.find(u => u.email.toLowerCase() === cleanEmail);
    if (existing && existing.accountVerified !== false) {
      return { ok: false, error: 'An account with this email already exists. Please log in instead.' };
    }
    return { ok: true };
  }

  signup(name, email, password) {
    const cleanEmail = (email || '').trim().toLowerCase();
    const existing = this.db.data.users.find(u => u.email.toLowerCase() === cleanEmail);
    if (existing && existing.accountVerified !== false) {
      return null;
    }

    if (existing) {
      existing.name = name.trim() || existing.name;
      existing.password = password;
      existing.verified = false;
      existing.accountVerified = false;
      existing.onboarded = false;
      this.db.data.session.currentUserId = existing.id;
    } else {
      const userRecord = {
        id: 'usr_' + Date.now(),
        name: name.trim() || 'User',
        email: cleanEmail,
        password,
        verified: false,
        accountVerified: false,
        onboarded: false
      };
      this.db.data.users.push(userRecord);
      this.db.data.session.currentUserId = userRecord.id;
    }

    this.db.data.session.pendingVerificationEmail = cleanEmail;
    this.db.data.session.pendingVerificationPurpose = 'AccountVerification';
    this.db.data.session.loggedIn = true;
    this.db.save();
    return this.getCurrentUser();
  }

  validatePasswordResetEmail(email) {
    const cleanEmail = (email || '').trim().toLowerCase();
    if (!Authentication.isValidEmail(cleanEmail)) {
      return { ok: false, error: 'Please enter a valid email address.' };
    }
    const userRecord = this.db.data.users.find(u => u.email.toLowerCase() === cleanEmail);
    if (!userRecord || userRecord.accountVerified === false) {
      return { ok: false, error: 'No account found with this email. Please create an account first.' };
    }
    return { ok: true };
  }

  requestPasswordReset(email) {
    const cleanEmail = (email || '').trim().toLowerCase();
    const userRecord = this.db.data.users.find(u => u.email.toLowerCase() === cleanEmail);
    if (!userRecord || userRecord.accountVerified === false) {
      return null;
    }
    userRecord.verified = false;
    this.db.data.session.currentUserId = userRecord.id;
    this.db.data.session.pendingVerificationEmail = cleanEmail;
    this.db.data.session.pendingVerificationPurpose = 'PasswordReset';
    this.db.data.session.loggedIn = true;
    this.db.save();
    return cleanEmail;
  }

  resetPassword(email, newPassword) {
    const cleanEmail = (email || '').trim().toLowerCase();
    const userRecord = this.db.data.users.find(u => u.email.toLowerCase() === cleanEmail);
    if (userRecord) {
      userRecord.password = newPassword;
      userRecord.verified = false;
      userRecord.accountVerified = true;
    }
    this.db.data.session.pendingVerificationEmail = '';
    this.db.data.session.pendingVerificationPurpose = 'AccountVerification';
    this.db.data.session.loggedIn = false;
    this.db.save();
  }

  logout() {
    const u = this.db.data.users.find(x => x.id === this.db.data.session.currentUserId);
    if (u) u.verified = false;
    this.db.data.session.pendingVerificationEmail = '';
    this.db.data.session.pendingVerificationPurpose = 'AccountVerification';
    this.db.data.session.loggedIn = false;
    this.db.save();
  }

  completeOnboarding() {
    const u = this.db.data.users.find(x => x.id === this.db.data.session.currentUserId);
    if (u) {
      u.onboarded = true;
      this.db.save();
    }
  }
}

function getApiBaseUrl() {
  const { protocol, hostname, port } = window.location;
  if (protocol.startsWith('http') && (port === '5000' || (!port && hostname !== 'localhost' && hostname !== '127.0.0.1'))) {
    return '';
  }
  return 'http://localhost:5000';
}

// Connects frontend to backend APIs (Auth, Subscriptions, Bills, Expenses, Reports) using fetch()
class BackendApi {
  static async getUserByEmail(email) {
    const res = await fetch(`${getApiBaseUrl()}/api/auth/by-email?email=${encodeURIComponent(email)}`);
    return res.json();
  }

  static async ensureUser({ name, email, password }) {
    const res = await fetch(`${getApiBaseUrl()}/api/auth/ensure-user`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ name, email, password })
    });
    return res.json();
  }

  static async login(email, password) {
    const res = await fetch(`${getApiBaseUrl()}/api/auth/login`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ email, password })
    });
    return res.json();
  }

  static async signup(name, email, password) {
    const res = await fetch(`${getApiBaseUrl()}/api/auth/signup`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ name, email, password })
    });
    return res.json();
  }

  static async getSubscriptions(userId) {
    const res = await fetch(`${getApiBaseUrl()}/api/subscriptions/user/${userId}`);
    return res.json();
  }

  static async createSubscription(subscription) {
    const res = await fetch(`${getApiBaseUrl()}/api/subscriptions`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(subscription)
    });
    return res.json();
  }

  static async updateSubscription(subscriptionId, subscription) {
    const res = await fetch(`${getApiBaseUrl()}/api/subscriptions/${subscriptionId}`, {
      method: 'PUT',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(subscription)
    });
    return res.json();
  }

  static async deleteSubscription(subscriptionId, userId = 1) {
    const res = await fetch(`${getApiBaseUrl()}/api/subscriptions/${subscriptionId}?userId=${userId}`, {
      method: 'DELETE'
    });
    return res.json();
  }

  static async getBills(userId) {
    const res = await fetch(`${getApiBaseUrl()}/api/bills/user/${userId}`);
    return res.json();
  }

  static async createBill(bill) {
    const res = await fetch(`${getApiBaseUrl()}/api/bills`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(bill)
    });
    return res.json();
  }

  static async payBill(billId) {
    const res = await fetch(`${getApiBaseUrl()}/api/bills/${billId}/pay`, {
      method: 'POST'
    });
    return res.json();
  }

  static async getExpenseSummary(userId) {
    const res = await fetch(`${getApiBaseUrl()}/api/expenses/summary/${userId}`);
    return res.json();
  }

  static async setMonthlyBudget(userId, monthlySpendingLimit) {
    const res = await fetch(`${getApiBaseUrl()}/api/expenses/budget`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ userId, monthlySpendingLimit })
    });
    return res.json();
  }

  static async getMonthlyReport(userId) {
    const res = await fetch(`${getApiBaseUrl()}/api/reports/monthly/${userId}`);
    return res.json();
  }
}

class EmailVerification {
  constructor(db) {
    this.db = db;
  }

  getTargetEmail() {
    return this.db.data.session.pendingVerificationEmail || '';
  }

  getPurpose() {
    return this.db.data.session.pendingVerificationPurpose || 'AccountVerification';
  }

  async sendCode(email, purpose) {
    const targetEmail = (email || this.getTargetEmail()).trim();
    const resolvedPurpose = purpose || this.getPurpose();
    if (!targetEmail) {
      return { ok: false, error: 'Email address is required.' };
    }

    try {
      const response = await fetch(`${getApiBaseUrl()}/api/otp/send`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ email: targetEmail, purpose: resolvedPurpose })
      });
      const payload = await response.json().catch(() => ({}));
      if (!response.ok || !payload.ok) {
        return {
          ok: false,
          error: payload.error || 'Could not send verification code to Gmail.'
        };
      }
      return { ok: true, message: payload.message || `Verification code sent to ${targetEmail}.` };
    } catch {
      return {
        ok: false,
        error: 'Cannot reach Billevo OTP server (http://localhost:5000). Please start the backend server first.'
      };
    }
  }

  async verifyCode(code, purpose) {
    const clean = String(code || '').replace(/\D/g, '');
    if (clean.length !== 6) {
      return { ok: false, error: 'Please enter all 6 digits.' };
    }

    const targetEmail = this.getTargetEmail().trim();
    const resolvedPurpose = purpose || this.getPurpose();
    if (!targetEmail) {
      return { ok: false, error: 'No email pending verification. Please log in again.' };
    }

    try {
      const response = await fetch(`${getApiBaseUrl()}/api/otp/verify`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ email: targetEmail, code: clean, purpose: resolvedPurpose })
      });
      const payload = await response.json().catch(() => ({}));
      if (!response.ok || !payload.ok) {
        return {
          ok: false,
          error: payload.error || 'Invalid or expired OTP code.'
        };
      }

      const u = this.db.data.users.find(x => x.id === this.db.data.session.currentUserId);
      if (u) {
        u.verified = true;
        if (resolvedPurpose === 'AccountVerification') {
          u.accountVerified = true;
        }
        this.db.save();
      }
      return { ok: true, message: payload.message || 'Email verified successfully.' };
    } catch {
      return {
        ok: false,
        error: 'Cannot reach Billevo OTP server (http://localhost:5000). Please start the backend server first.'
      };
    }
  }
}

class SubscriptionManager {
  constructor(db) {
    this.db = db;
  }

  getAll() {
    return this.db.data.subscriptions.map(s => new Subscription(s));
  }

  add({ name, amount, cycle, dueDate, manualStatus = 'auto' }) {
    const isPaid = manualStatus === 'paid';
    const newSub = {
      id: 'sub_' + Date.now(),
      name: name.trim(),
      amount: Number(amount),
      cycle,
      dueDate,
      paid: isPaid,
      paidDate: isPaid ? REFERENCE_TODAY : null,
      manualStatus: isPaid ? 'auto' : manualStatus
    };
    this.db.data.subscriptions.push(newSub);
    this.db.save();
    return new Subscription(newSub);
  }

  update(id, { name, amount, cycle, dueDate, manualStatus = 'auto' }) {
    const target = this.db.data.subscriptions.find(s => s.id === id);
    if (!target) return null;

    target.name = name.trim();
    target.amount = Number(amount);
    target.cycle = cycle;
    target.dueDate = dueDate;

    if (manualStatus === 'paid') {
      target.paid = true;
      target.paidDate = target.paidDate || REFERENCE_TODAY;
      target.manualStatus = 'auto';
    } else {
      target.paid = false;
      target.paidDate = null;
      target.manualStatus = manualStatus;
    }

    this.db.save();
    return new Subscription(target);
  }

  delete(id) {
    this.db.data.subscriptions = this.db.data.subscriptions.filter(s => s.id !== id);
    this.db.data.payments = this.db.data.payments.filter(p => p.billId !== id);
    this.db.save();
  }
}

class BillManager {
  constructor(db) {
    this.db = db;
  }

  getBills(filter = 'all') {
    const bills = this.db.data.subscriptions.map(s => new Bill(s));
    if (filter === 'unpaid') return bills.filter(b => !b.paid);
    if (filter === 'paid') return bills.filter(b => b.paid);
    return bills;
  }

  getBillById(id) {
    const sub = this.db.data.subscriptions.find(s => s.id === id);
    return sub ? new Bill(sub) : null;
  }

  getNextUnpaidBill() {
    const unpaid = this.getBills('unpaid').sort((a, b) => a.dueDate.localeCompare(b.dueDate));
    return unpaid[0] || null;
  }

  togglePaid(id) {
    const target = this.db.data.subscriptions.find(s => s.id === id);
    if (!target) return null;

    target.paid = !target.paid;
    if (target.paid) {
      target.paidDate = REFERENCE_TODAY;
      target.manualStatus = 'auto';
      this.db.data.payments.push(
        new Payment({
          id: 'pay_' + Date.now(),
          billId: target.id,
          amount: target.amount,
          paidAt: REFERENCE_TODAY
        })
      );
    } else {
      target.paidDate = null;
    }

    this.db.save();
    return new Bill(target);
  }

  getRemindersForBill(bill) {
    if (!bill) return [];
    const twoDaysBefore = addDaysISO(bill.dueDate, -2);
    return [
      new Reminder({
        billId: bill.id,
        billName: bill.name,
        offsetLabel: '2 days before',
        dateISO: twoDaysBefore
      }),
      new Reminder({
        billId: bill.id,
        billName: bill.name,
        offsetLabel: 'On due date',
        dateISO: bill.dueDate
      })
    ];
  }

  getUpcomingReminders() {
    const unpaid = this.getBills('unpaid').sort((a, b) => a.dueDate.localeCompare(b.dueDate));
    const list = [];
    unpaid.forEach(bill => {
      list.push(...this.getRemindersForBill(bill));
    });
    return list;
  }
}

class ExpenseManager {
  constructor(db) {
    this.db = db;
    if (!Array.isArray(this.db.data.expenses)) {
      this.db.data.expenses = [];
    }
  }

  getBudget() {
    return new Budget(this.db.data.budgetLimit);
  }

  setBudgetLimit(limit, { period = 'Monthly', paymentMethod = 'Cash' } = {}) {
    const raw = Math.max(1, Number(limit) || 3000);
    const parsed = period === 'Yearly' ? Math.round(raw / 12) : Math.round(raw);
    this.db.data.budgetLimit = Math.max(1, parsed);
    this.db.data.budgetPeriod = period;
    this.db.data.budgetPaymentMethod = paymentMethod;
    this.db.save();
    return new Budget(this.db.data.budgetLimit);
  }

  getExpenses() {
    return Array.isArray(this.db.data.expenses) ? this.db.data.expenses : [];
  }

  addExpense({ amount, period, paymentMethod }) {
    if (!Array.isArray(this.db.data.expenses)) {
      this.db.data.expenses = [];
    }
    const cleanAmount = Math.max(1, Number(amount) || 0);
    const expense = {
      id: 'exp_' + Date.now(),
      amount: cleanAmount,
      period: period === 'Yearly' ? 'Yearly' : 'Monthly',
      paymentMethod: (paymentMethod || 'Cash').trim(),
      createdAt: new Date().toISOString().slice(0, 10)
    };
    this.db.data.expenses.unshift(expense);
    this.db.save();
    return expense;
  }

  deleteExpense(id) {
    if (!Array.isArray(this.db.data.expenses)) return;
    this.db.data.expenses = this.db.data.expenses.filter(e => e.id !== id);
    this.db.save();
  }

  getMonthlyExpenseEquivalent(expense) {
    return expense.period === 'Yearly'
      ? Math.round(expense.amount / 12)
      : expense.amount;
  }

  getMonthlySummary() {
    const subs = this.db.data.subscriptions.map(s => new Bill(s));
    const totalThisMonth = subs.reduce((sum, s) => sum + s.amount, 0);
    const unpaidBills = subs.filter(s => !s.paid);
    const budget = this.getBudget();
    const budgetLeft = Math.max(0, budget.monthlyLimit - totalThisMonth);
    const percentUsed = budget.monthlyLimit > 0
      ? Math.min(100, Math.max(0, Math.round((totalThisMonth / budget.monthlyLimit) * 100)))
      : 0;
    const nextUnpaid = [...unpaidBills].sort((a, b) => a.dueDate.localeCompare(b.dueDate))[0] || null;

    return {
      totalThisMonth,
      unpaidCount: unpaidBills.length,
      budgetLimit: budget.monthlyLimit,
      budgetLeft,
      percentUsed,
      nextDueLabel: nextUnpaid ? formatShortDate(nextUnpaid.dueDate) : 'All paid'
    };
  }

  getSpendBreakdown() {
    const subs = [...this.db.data.subscriptions].sort((a, b) => b.amount - a.amount);
    const maxAmount = Math.max(...subs.map(s => s.amount), 1);
    return subs.map(s => ({
      id: s.id,
      name: s.name,
      amount: s.amount,
      sharePercent: Math.round((s.amount / maxAmount) * 100)
    }));
  }

  getMonthlySeries() {
    const summary = this.getMonthlySummary();
    const history = (this.db.data.historyMonths || []).map(m => ({
      ...m,
      isCurrent: false
    }));
    const now = new Date();
    const curKey = MONTH_NAMES[now.getMonth()];
    const curLabel = `${curKey} ${now.getFullYear()}`;
    history.push({
      key: curKey,
      label: curLabel,
      total: summary.totalThisMonth,
      isCurrent: true
    });
    return history;
  }

  getYearlyTotal() {
    return this.getMonthlySeries().reduce((sum, m) => sum + m.total, 0);
  }
}

class ReportManager {
  constructor(db, expenseManager, billManager) {
    this.db = db;
    this.expenseManager = expenseManager;
    this.billManager = billManager;
  }

  getSavedReports() {
    return this.db.data.savedReports;
  }

  saveReport(type = 'monthly') {
    const summary = this.expenseManager.getMonthlySummary();
    const yearlyTotal = this.expenseManager.getYearlyTotal();
    const bills = this.billManager.getBills('all');
    const paidCount = bills.filter(b => b.paid).length;
    const unpaidCount = bills.filter(b => !b.paid).length;

    const now = new Date();
    const timestamp = now.toLocaleString('en-US', {
      month: 'short',
      day: 'numeric',
      hour: '2-digit',
      minute: '2-digit'
    });

    const report = {
      id: 'rep_' + Date.now(),
      type,
      title: type === 'yearly' ? 'Yearly Report · 2026' : 'Monthly Report · Nov 2026',
      period: type === 'yearly' ? 'Jun – Nov 2026' : 'November 2026',
      totalAmount: type === 'yearly' ? yearlyTotal : summary.totalThisMonth,
      budgetLimit: summary.budgetLimit,
      percentUsed: summary.percentUsed,
      paidCount,
      unpaidCount,
      createdAt: timestamp,
      items: bills.map(b => ({
        name: b.name,
        amount: b.amount,
        dueDate: formatShortDate(b.dueDate),
        status: b.getStatus().label
      }))
    };

    this.db.data.savedReports.unshift(report);
    this.db.save();
    return report;
  }

  deleteReport(id) {
    this.db.data.savedReports = this.db.data.savedReports.filter(r => r.id !== id);
    this.db.save();
  }
}

window.BillevoModels = {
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
};
