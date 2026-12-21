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
    const svgH = 180;
    const padLeft = 42;
    const padRight = 18;
    const padTop = 22;
    const padBottom = 28;
    const plotW = svgW - padLeft - padRight;
    const plotH = svgH - padTop - padBottom;

    // Gridlines at multiples of `step`
    const ticks = [];
    for (let val = step; val <= yMax; val += step) {
      ticks.push(val);
    }

    const isLight = document.documentElement.getAttribute('data-theme') === 'light';
    const axisStroke = isLight ? 'rgba(15, 23, 42, 0.12)' : 'rgba(148, 163, 184, 0.18)';
    const gridStroke = isLight ? 'rgba(15, 23, 42, 0.06)' : 'rgba(148, 163, 184, 0.08)';
    const labelColor = isLight ? '#64748B' : '#94A3B8';
    const mintLabel = isLight ? '#0F766E' : '#2DD4BF';
    const barViolet = isLight ? '#2563EB' : '#3B82F6';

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

    // Clean slim rounded bars (never stretches weirdly even with 1 month)
    const barGradId = `cleanBarGrad_${Math.random().toString(36).slice(2, 8)}`;
    const maxSlotW = 90;
    const totalBarsW = Math.min(plotW, series.length * maxSlotW);
    const startX = padLeft + (plotW - totalBarsW) / 2;
    const colW = totalBarsW / series.length;
    const barW = Math.min(38, colW * 0.52);
    const baseY = padTop + plotH;

    let barsSvg = '';
    series.forEach((item, idx) => {
      const barH = item.total > 0 ? Math.max(6, (item.total / yMax) * plotH) : 3;
      const x = startX + idx * colW + (colW - barW) / 2;
      const y = baseY - barH;
      const isSelected = item.key === selected.key;
      const fill = isSelected ? `url(#${barGradId})` : barViolet;
      const textFill = isSelected ? mintLabel : labelColor;
      const textWeight = isSelected ? '700' : '500';
      const valText = item.total > 0 ? formatRs(item.total) : 'Rs. 0';

      barsSvg += `
        <g class="chart-bar-group" data-month="${item.key}" role="button" tabindex="0" aria-label="${item.label}: ${formatRs(item.total)}" style="cursor:pointer;">
          <title>${item.label}: ${formatRs(item.total)}</title>
          <rect class="chart-bar-rect" x="${x}" y="${baseY}" width="${barW}" height="0" rx="5" ry="5" fill="${fill}" data-target-y="${y}" data-target-h="${barH}" style="transition: y 0.5s cubic-bezier(0.22,1,0.36,1), height 0.5s cubic-bezier(0.22,1,0.36,1);" />
          <text x="${x + barW / 2}" y="${Math.max(12, y - 6)}" text-anchor="middle" fill="${textFill}" font-size="10" font-weight="600" font-family="Inter, sans-serif">
            ${valText}
          </text>
          <text x="${x + barW / 2}" y="${svgH - 8}" text-anchor="middle" fill="${textFill}" font-size="11" font-weight="${textWeight}" font-family="Inter, sans-serif">
            ${item.key}
          </text>
        </g>
      `;
    });

    containerEl.innerHTML = `
      <svg class="chart-svg" viewBox="0 0 ${svgW} ${svgH}" style="width:100%; max-height:185px; display:block;" role="img" aria-label="Monthly spending bar chart">
        <defs>
          <linearGradient id="${barGradId}" x1="0" y1="0" x2="0" y2="1">
            <stop offset="0%" stop-color="#14B8A6" />
            <stop offset="100%" stop-color="#2563EB" />
          </linearGradient>
        </defs>
        ${gridSvg}
        <line x1="${padLeft}" y1="${padTop}" x2="${padLeft}" y2="${baseY}" stroke="${axisStroke}" stroke-width="1" />
        <line x1="${padLeft}" y1="${baseY}" x2="${svgW - padRight}" y2="${baseY}" stroke="${axisStroke}" stroke-width="1" />
        ${barsSvg}
        ${budgetLineSvg}
      </svg>
    `;

    // Smooth bar grow animation
    requestAnimationFrame(() => {
      containerEl.querySelectorAll('.chart-bar-rect').forEach(rect => {
        rect.setAttribute('y', rect.getAttribute('data-target-y'));
        rect.setAttribute('height', rect.getAttribute('data-target-h'));
      });
    });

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

  function renderBudgetDonutChart({ containerEl, summary, activeCategory = 'used' }) {
    if (!containerEl || !summary) return;

    const isLight = document.documentElement.getAttribute('data-theme') === 'light';
    const pct = Math.max(0, summary.percentUsed);
    const leftPct = Math.max(0, Math.min(100, 100 - pct));
    const usedColor = pct > 100 ? '#E11D48' : pct >= 75 ? '#D97706' : '#0D9488';
    const leftColor = '#2563EB';
    const limitColor = isLight ? '#475569' : '#94A3B8';
    const trackColor = isLight ? 'rgba(99, 102, 241, 0.12)' : 'rgba(148, 163, 184, 0.18)';
    const textPrimary = isLight ? '#0F172A' : '#F8FAFC';
    const textMuted = isLight ? '#64748B' : '#94A3B8';

    const radius = 58;
    const circumference = 2 * Math.PI * radius;

    let displayPct = Math.min(100, pct);
    let centerBig = `${pct}%`;
    let centerSmall = 'used';
    let ringColor = usedColor;

    if (activeCategory === 'left') {
      displayPct = leftPct;
      centerBig = `${leftPct}%`;
      centerSmall = summary.budgetLeft < 0 ? 'over' : 'left';
      ringColor = summary.budgetLeft < 0 ? '#FF4D6D' : leftColor;
    } else if (activeCategory === 'limit') {
      displayPct = 100;
      centerBig = '100%';
      centerSmall = 'limit';
      ringColor = limitColor;
    }

    const dashOffset = circumference * (1 - displayPct / 100);
    const leftText = summary.budgetLeft < 0
      ? `Over by ${formatRs(Math.abs(summary.budgetLeft))}`
      : formatRs(summary.budgetLeft);

    const rowStyle = key =>
      `cursor:pointer; padding:6px 8px; border-radius:8px; transition:background 0.2s, opacity 0.2s; ${
        activeCategory === key
          ? `background:${isLight ? 'rgba(124,58,237,0.12)' : 'rgba(124,58,237,0.22)'};`
          : 'opacity:0.72;'
      }`;

    containerEl.innerHTML = `
      <div class="donut-layout">
        <div class="donut-svg-wrap">
          <svg viewBox="0 0 160 160" width="168" height="168" role="img" aria-label="Monthly budget donut chart">
            <circle cx="80" cy="80" r="${radius}" fill="none" stroke="${trackColor}" stroke-width="18" />
            <circle
              class="donut-progress-arc"
              cx="80" cy="80" r="${radius}"
              fill="none"
              stroke="${ringColor}"
              stroke-width="18"
              stroke-linecap="round"
              stroke-dasharray="${circumference.toFixed(2)}"
              stroke-dashoffset="${circumference.toFixed(2)}"
              data-target-offset="${dashOffset.toFixed(2)}"
              transform="rotate(-90 80 80)"
              style="transition: stroke-dashoffset 0.7s cubic-bezier(0.22,1,0.36,1), stroke 0.25s ease;"
            />
            <text x="80" y="77" text-anchor="middle" fill="${textPrimary}" font-family="Space Grotesk, sans-serif" font-size="24" font-weight="700">
              ${centerBig}
            </text>
            <text x="80" y="97" text-anchor="middle" fill="${textMuted}" font-family="Inter, sans-serif" font-size="11.5" font-weight="500">
              ${centerSmall}
            </text>
          </svg>
        </div>

        <div class="donut-legend">
          <div class="donut-legend-row" data-donut-cat="used" role="button" tabindex="0" style="${rowStyle('used')}">
            <span class="legend-label"><span class="legend-dot" style="background:${usedColor};"></span>Used</span>
            <strong>${formatRs(summary.totalThisMonth)}</strong>
          </div>
          <div class="donut-legend-row" data-donut-cat="left" role="button" tabindex="0" style="${rowStyle('left')}">
            <span class="legend-label"><span class="legend-dot" style="background:${leftColor};"></span>Budget left</span>
            <strong class="${summary.budgetLeft < 0 ? 'text-red' : 'text-amber'}">${leftText}</strong>
          </div>
          <div class="donut-legend-row" data-donut-cat="limit" role="button" tabindex="0" style="${rowStyle('limit')}">
            <span class="legend-label"><span class="legend-dot" style="background:${limitColor};"></span>Monthly limit</span>
            <strong>${formatRs(summary.budgetLimit)}</strong>
          </div>
        </div>
      </div>
    `;

    // Animate donut arc smoothly
    requestAnimationFrame(() => {
      const arc = containerEl.querySelector('.donut-progress-arc');
      if (arc) {
        arc.setAttribute('stroke-dashoffset', arc.getAttribute('data-target-offset'));
      }
    });

    // Clicking a legend item shows only that category on the donut chart
    containerEl.querySelectorAll('[data-donut-cat]').forEach(row => {
      const handler = () => {
        const cat = row.getAttribute('data-donut-cat');
        renderBudgetDonutChart({ containerEl, summary, activeCategory: cat });
      };
      row.addEventListener('click', handler);
      row.addEventListener('keydown', e => {
        if (e.key === 'Enter' || e.key === ' ') {
          e.preventDefault();
          handler();
        }
      });
    });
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
      paid: isLight ? '#0F766E' : '#14B8A6',
      due_today: '#D97706',
      due_soon: '#D97706',
      upcoming: '#2563EB',
      overdue: '#D97706'
    };

    const counts = { paid: 0, due_today: 0, due_soon: 0, upcoming: 0, overdue: 0 };
    bills.forEach(b => {
      const st = b.getStatus().key;
      counts[st] = (counts[st] || 0) + 1;
    });

    const maxAmount = Math.max(...bills.map(b => b.amount), 500);
    const yMax = Math.ceil((maxAmount * 1.2) / 500) * 500;

    const svgW = 500;
    const svgH = 175;
    const padLeft = 20;
    const padRight = 20;
    const padTop = 22;
    const padBottom = 30;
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
      <svg class="chart-svg" viewBox="0 0 ${svgW} ${svgH}" style="width:100%; max-height:170px; display:block;" role="img" aria-label="Bills status and amount chart">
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
