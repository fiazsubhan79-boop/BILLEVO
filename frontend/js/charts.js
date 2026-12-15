/**
 * Billevo — Interactive SVG Monthly Spending Chart
 * Matches PPT Slides 9 & 13 with live budget line, clickable bars, and dark/light theme support.
 */

(function () {
  const { formatRs } = window.BillevoModels;

  function renderSpendingChart({
    containerEl,
    summaryEl,
    series,
    budgetLimit,
    yearlyTotal,
    selectedKey,
    onSelectMonth,
    showYearlyTotal = true
  }) {
    if (!containerEl || !summaryEl) return;

    const selected = series.find(m => m.key === selectedKey) || series[series.length - 1];
    const selectedPct = budgetLimit > 0 ? Math.round((selected.total / budgetLimit) * 100) : 0;

    summaryEl.innerHTML = `
      <span><strong>${selected.label}:</strong> ${formatRs(selected.total)}</span>
      <span class="text-mint"><strong>${selectedPct}%</strong> of budget</span>
      ${showYearlyTotal ? `<span style="color: var(--text-secondary);">Yearly total so far: <strong style="color: var(--text-primary);">${formatRs(yearlyTotal)}</strong></span>` : ''}
    `;

    // Determine Y-axis ceiling (nearest 1,000 above max(data, budget))
    const maxData = Math.max(...series.map(m => m.total), budgetLimit, 1000);
    const step = maxData > 6000 ? 2000 : 1000;
    const yMax = Math.ceil((maxData * 1.12) / step) * step;

    const svgW = 560;
    const svgH = 225;
    const padLeft = 36;
    const padRight = 16;
    const padTop = 26;
    const padBottom = 30;
    const plotW = svgW - padLeft - padRight;
    const plotH = svgH - padTop - padBottom;

    // Gridlines at multiples of `step`
    const ticks = [];
    for (let val = step; val <= yMax; val += step) {
      ticks.push(val);
    }

    const isLight = document.documentElement.getAttribute('data-theme') === 'light';
    const axisStroke = isLight ? 'rgba(22, 16, 48, 0.14)' : 'rgba(255, 255, 255, 0.12)';
    const gridStroke = isLight ? 'rgba(22, 16, 48, 0.06)' : 'rgba(255, 255, 255, 0.05)';
    const labelColor = isLight ? '#7C7699' : '#7C759E';
    const mintLabel = isLight ? '#009B86' : '#00F5D4';
    const barViolet = isLight ? '#7C3AED' : '#5B2CC9';

    let gridSvg = '';
    ticks.forEach(val => {
      const y = padTop + plotH - (val / yMax) * plotH;
      const tickLabel = val >= 1000 ? `${Math.round(val / 1000)}k` : `${val}`;
      gridSvg += `
        <line x1="${padLeft}" y1="${y}" x2="${svgW - padRight}" y2="${y}" stroke="${gridStroke}" stroke-dasharray="3 4" />
        <text x="${padLeft - 8}" y="${y + 4}" text-anchor="end" fill="${labelColor}" font-size="11" font-family="Inter, sans-serif">${tickLabel}</text>
      `;
    });

    // Budget dashed threshold line
    const clampedBudget = Math.min(budgetLimit, yMax);
    const budgetY = padTop + plotH - (clampedBudget / yMax) * plotH;
    const budgetLineSvg = `
      <line x1="${padLeft}" y1="${budgetY}" x2="${svgW - padRight}" y2="${budgetY}" stroke="#FFB703" stroke-width="1.8" stroke-dasharray="5 4" />
      <text x="${svgW - padRight - 2}" y="${Math.max(14, budgetY - 7)}" text-anchor="end" fill="#FFB703" font-size="11" font-weight="600" font-family="Inter, sans-serif">
        Budget ${formatRs(budgetLimit)}
      </text>
    `;

    // Bars
    const colW = plotW / series.length;
    const barW = Math.min(62, colW * 0.7);
    const gradId = `mintVioletGrad_${Math.random().toString(36).slice(2, 8)}`;

    let barsSvg = '';
    series.forEach((item, idx) => {
      const barH = Math.max(4, (item.total / yMax) * plotH);
      const x = padLeft + idx * colW + (colW - barW) / 2;
      const y = padTop + plotH - barH;
      const isSelected = item.key === selected.key;
      const fill = isSelected ? `url(#${gradId})` : barViolet;
      const textFill = isSelected ? mintLabel : labelColor;
      const textWeight = isSelected ? '700' : '500';

      barsSvg += `
        <g class="chart-bar-group" data-month="${item.key}" role="button" tabindex="0" aria-label="${item.label}: ${formatRs(item.total)}">
          <title>${item.label}: ${formatRs(item.total)}</title>
          <rect class="chart-bar-rect" x="${x}" y="${y}" width="${barW}" height="${barH}" rx="6" ry="6" fill="${fill}" />
          <text x="${x + barW / 2}" y="${svgH - 8}" text-anchor="middle" fill="${textFill}" font-size="11.5" font-weight="${textWeight}" font-family="Inter, sans-serif">
            ${item.key}
          </text>
        </g>
      `;
    });

    containerEl.innerHTML = `
      <svg class="chart-svg" viewBox="0 0 ${svgW} ${svgH}" role="img" aria-label="Monthly spending bar chart">
        <defs>
          <linearGradient id="${gradId}" x1="0" y1="0" x2="0" y2="1">
            <stop offset="0%" stop-color="#00F5D4" />
            <stop offset="100%" stop-color="#6D28D9" />
          </linearGradient>
        </defs>
        ${gridSvg}
        <line x1="${padLeft}" y1="${padTop}" x2="${padLeft}" y2="${padTop + plotH}" stroke="${axisStroke}" stroke-width="1" />
        <line x1="${padLeft}" y1="${padTop + plotH}" x2="${svgW - padRight}" y2="${padTop + plotH}" stroke="${axisStroke}" stroke-width="1" />
        ${barsSvg}
        ${budgetLineSvg}
      </svg>
    `;

    containerEl.querySelectorAll('.chart-bar-group').forEach(group => {
      const handler = () => {
        const key = group.getAttribute('data-month');
        if (onSelectMonth) onSelectMonth(key);
      };
      group.addEventListener('click', handler);
      group.addEventListener('keydown', e => {
        if (e.key === 'Enter' || e.key === ' ') {
          e.preventDefault();
          handler();
        }
      });
    });
  }

  function renderBudgetDonutChart({ containerEl, summary }) {
    if (!containerEl || !summary) return;

    const isLight = document.documentElement.getAttribute('data-theme') === 'light';
    const pct = Math.max(0, summary.percentUsed);
    const clampedPct = Math.min(100, pct);
    const usedColor = pct > 100 ? '#FF4D6D' : pct >= 75 ? '#FFB703' : '#00F5D4';
    const trackColor = isLight ? 'rgba(124, 58, 237, 0.14)' : 'rgba(124, 58, 237, 0.24)';
    const textPrimary = isLight ? '#161030' : '#FFFFFF';
    const textMuted = isLight ? '#7C7699' : '#A9A2C6';

    const radius = 58;
    const circumference = 2 * Math.PI * radius;
    const dashOffset = circumference * (1 - clampedPct / 100);
    const leftText = summary.budgetLeft < 0
      ? `Over by ${formatRs(Math.abs(summary.budgetLeft))}`
      : formatRs(summary.budgetLeft);

    containerEl.innerHTML = `
      <div class="donut-layout">
        <div class="donut-svg-wrap">
          <svg viewBox="0 0 160 160" width="168" height="168" role="img" aria-label="Monthly budget donut chart">
            <circle cx="80" cy="80" r="${radius}" fill="none" stroke="${trackColor}" stroke-width="18" />
            <circle
              cx="80" cy="80" r="${radius}"
              fill="none"
              stroke="${usedColor}"
              stroke-width="18"
              stroke-linecap="round"
              stroke-dasharray="${circumference.toFixed(2)}"
              stroke-dashoffset="${dashOffset.toFixed(2)}"
              transform="rotate(-90 80 80)"
            />
            <text x="80" y="77" text-anchor="middle" fill="${textPrimary}" font-family="Space Grotesk, sans-serif" font-size="24" font-weight="700">
              ${pct}%
            </text>
            <text x="80" y="97" text-anchor="middle" fill="${textMuted}" font-family="Inter, sans-serif" font-size="11.5" font-weight="500">
              used
            </text>
          </svg>
        </div>

        <div class="donut-legend">
          <div class="donut-legend-row">
            <span class="legend-label"><span class="legend-dot" style="background:${usedColor};"></span>Used</span>
            <strong>${formatRs(summary.totalThisMonth)}</strong>
          </div>
          <div class="donut-legend-row">
            <span class="legend-label"><span class="legend-dot" style="background:#7C3AED;"></span>Budget left</span>
            <strong class="${summary.budgetLeft < 0 ? 'text-red' : 'text-amber'}">${leftText}</strong>
          </div>
          <div class="donut-legend-row">
            <span class="legend-label"><span class="legend-dot" style="background:${trackColor}; border:1px solid #7C3AED;"></span>Monthly limit</span>
            <strong>${formatRs(summary.budgetLimit)}</strong>
          </div>
        </div>
      </div>
    `;
  }

  function renderBillsChart({ containerEl, bills }) {
    if (!containerEl) return;

    if (!bills || !bills.length) {
      containerEl.innerHTML = `<p class="empty-state-text">No bills to chart yet.</p>`;
      return;
    }

    const isLight = document.documentElement.getAttribute('data-theme') === 'light';
    const axisStroke = isLight ? 'rgba(22, 16, 48, 0.14)' : 'rgba(255, 255, 255, 0.12)';
    const gridStroke = isLight ? 'rgba(22, 16, 48, 0.06)' : 'rgba(255, 255, 255, 0.05)';
    const labelColor = isLight ? '#544D73' : '#A9A2C6';
    const valueColor = isLight ? '#161030' : '#FFFFFF';

    const statusColors = {
      paid: isLight ? '#00B89C' : '#00F5D4',
      due_today: '#FFB703',
      due_soon: '#FFB703',
      upcoming: '#7C3AED',
      overdue: '#FF4D6D'
    };

    const counts = { paid: 0, due_today: 0, due_soon: 0, upcoming: 0, overdue: 0 };
    bills.forEach(b => {
      const st = b.getStatus().key;
      counts[st] = (counts[st] || 0) + 1;
    });

    const maxAmount = Math.max(...bills.map(b => b.amount), 500);
    const yMax = Math.ceil((maxAmount * 1.2) / 500) * 500;

    const svgW = 500;
    const svgH = 205;
    const padLeft = 20;
    const padRight = 20;
    const padTop = 26;
    const padBottom = 34;
    const plotW = svgW - padLeft - padRight;
    const plotH = svgH - padTop - padBottom;

    let gridSvg = '';
    [0.5, 1].forEach(frac => {
      const y = padTop + plotH - frac * plotH;
      gridSvg += `<line x1="${padLeft}" y1="${y}" x2="${svgW - padRight}" y2="${y}" stroke="${gridStroke}" stroke-dasharray="3 4" />`;
    });

    const colW = plotW / bills.length;
    const barW = Math.min(54, colW * 0.56);

    let barsSvg = '';
    bills.forEach((bill, idx) => {
      const st = bill.getStatus();
      const fill = statusColors[st.key] || '#7C3AED';
      const barH = Math.max(6, (bill.amount / yMax) * plotH);
      const x = padLeft + idx * colW + (colW - barW) / 2;
      const y = padTop + plotH - barH;
      const shortName = bill.name.length > 11 ? bill.name.slice(0, 10) + '…' : bill.name;

      barsSvg += `
        <g>
          <title>${bill.name}: ${formatRs(bill.amount)} (${st.label})</title>
          <text x="${x + barW / 2}" y="${y - 7}" text-anchor="middle" fill="${valueColor}" font-size="10.5" font-weight="600" font-family="Inter, sans-serif">
            ${formatRs(bill.amount)}
          </text>
          <rect x="${x}" y="${y}" width="${barW}" height="${barH}" rx="7" ry="7" fill="${fill}" />
          <text x="${x + barW / 2}" y="${svgH - 12}" text-anchor="middle" fill="${labelColor}" font-size="11" font-weight="500" font-family="Inter, sans-serif">
            ${shortName}
          </text>
        </g>
      `;
    });

    const pillsHtml = [
      counts.paid ? `<span class="status-pill pill-mint">${counts.paid} Paid</span>` : '',
      counts.due_today ? `<span class="status-pill pill-amber">${counts.due_today} Due today</span>` : '',
      counts.due_soon ? `<span class="status-pill pill-amber">${counts.due_soon} Due soon</span>` : '',
      counts.upcoming ? `<span class="status-pill pill-violet">${counts.upcoming} Upcoming</span>` : '',
      counts.overdue ? `<span class="status-pill pill-red">${counts.overdue} Overdue</span>` : ''
    ].filter(Boolean).join('');

    containerEl.innerHTML = `
      <div class="bills-chart-pills">${pillsHtml}</div>
      <svg class="chart-svg" viewBox="0 0 ${svgW} ${svgH}" role="img" aria-label="Bills status and amount chart">
        ${gridSvg}
        <line x1="${padLeft}" y1="${padTop + plotH}" x2="${svgW - padRight}" y2="${padTop + plotH}" stroke="${axisStroke}" stroke-width="1" />
        ${barsSvg}
      </svg>
    `;
  }

  window.BillevoCharts = {
    renderSpendingChart,
    renderBudgetDonutChart,
    renderBillsChart
  };
})();
