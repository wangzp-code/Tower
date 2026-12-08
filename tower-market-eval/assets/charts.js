// assets/charts.js — 《血肉拼装塔》评测报告图表
(function() {
  var style = getComputedStyle(document.documentElement);
  var accent = style.getPropertyValue('--accent').trim();
  var accent2 = style.getPropertyValue('--accent2').trim();
  var ink = style.getPropertyValue('--ink').trim();
  var muted = style.getPropertyValue('--muted').trim();
  var rule = style.getPropertyValue('--rule').trim();
  var bg2 = style.getPropertyValue('--bg2').trim();
  var warn = style.getPropertyValue('--warn').trim();

  var tooltipCfg = {
    appendToBody: true,
    backgroundColor: bg2,
    borderColor: rule,
    textStyle: { color: ink, fontSize: 12 }
  };
  var axisCommon = {
    axisLine: { lineStyle: { color: rule } },
    axisLabel: { color: muted, fontSize: 12 },
    splitLine: { lineStyle: { color: rule, type: 'dashed' } }
  };

  // ============ 图 2: 留存基准对照 ============
  var elR = document.getElementById('chart-retention');
  if (elR) {
    var chartR = echarts.init(elR, null, { renderer: 'svg' });
    chartR.setOption({
      animation: false,
      tooltip: Object.assign({ trigger: 'axis' }, tooltipCfg),
      legend: {
        textStyle: { color: ink, fontSize: 12 },
        top: 0, itemWidth: 14, itemHeight: 10
      },
      grid: { top: 46, left: 50, right: 24, bottom: 40 },
      xAxis: Object.assign({}, axisCommon, { type: 'category', data: ['D1 次留', 'D7 周留', 'D30 月留'] }),
      yAxis: Object.assign({}, axisCommon, { type: 'value', name: '%', nameTextStyle: { color: muted }, max: 45 }),
      series: [
        {
          name: '行业均值（2025 休闲/放置 Top200）',
          type: 'bar', barWidth: 22,
          data: [38.5, 17.8, 7.0],
          itemStyle: { color: accent2, borderRadius: [4, 4, 0, 0] },
          label: { show: true, position: 'top', color: muted, fontSize: 11, formatter: '{c}%' }
        },
        {
          name: '行业中位数',
          type: 'bar', barWidth: 22,
          data: [34.9, 14.6, 5.0],
          itemStyle: { color: 'rgba(192,105,232,0.45)', borderRadius: [4, 4, 0, 0] },
          label: { show: true, position: 'top', color: muted, fontSize: 11, formatter: '{c}%' }
        },
        {
          name: '本作及格线',
          type: 'bar', barWidth: 22,
          data: [28, 8, 3],
          itemStyle: { color: warn, borderRadius: [4, 4, 0, 0] },
          label: { show: true, position: 'top', color: muted, fontSize: 11, formatter: '{c}%' }
        },
        {
          name: '本作目标线',
          type: 'bar', barWidth: 22,
          data: [35, 12, 5],
          itemStyle: { color: accent, borderRadius: [4, 4, 0, 0] },
          label: { show: true, position: 'top', color: ink, fontSize: 11, fontWeight: 600, formatter: '{c}%' }
        }
      ]
    });
    window.addEventListener('resize', function() { chartR.resize(); });
  }

  // ============ 图 3: 竞品雷达 ============
  var elD = document.getElementById('chart-radar');
  if (elD) {
    var chartD = echarts.init(elD, null, { renderer: 'svg' });
    chartD.setOption({
      animation: false,
      tooltip: Object.assign({ trigger: 'item' }, tooltipCfg),
      legend: {
        textStyle: { color: ink, fontSize: 12 },
        top: 0, itemWidth: 14, itemHeight: 10
      },
      radar: {
        indicator: [
          { name: '玩法深度', max: 5 },
          { name: '题材差异化', max: 5 },
          { name: '长线内容', max: 5 },
          { name: '商业化成熟度', max: 5 },
          { name: '上手友好度', max: 5 }
        ],
        radius: '64%',
        splitNumber: 5,
        axisName: { color: ink, fontSize: 13 },
        splitLine: { lineStyle: { color: rule } },
        splitArea: { areaStyle: { color: ['rgba(69,212,200,0.02)', 'rgba(192,105,232,0.03)'] } },
        axisLine: { lineStyle: { color: rule } }
      },
      series: [{
        type: 'radar',
        symbolSize: 5,
        data: [
          {
            value: [4, 3, 5, 5, 4],
            name: '元气骑士（品类标杆）',
            lineStyle: { color: accent2, width: 2 },
            itemStyle: { color: accent2 },
            areaStyle: { color: 'rgba(192,105,232,0.10)' }
          },
          {
            value: [3, 2, 5, 4, 4],
            name: '不思议迷宫（策略收集标杆）',
            lineStyle: { color: muted, width: 1.5, type: 'dashed' },
            itemStyle: { color: muted },
            areaStyle: { color: 'rgba(152,161,179,0.06)' }
          },
          {
            value: [2, 3, 2, 3, 5],
            name: '山海吞噬进化（题材近似·休闲）',
            lineStyle: { color: warn, width: 1.5, type: 'dashed' },
            itemStyle: { color: warn },
            areaStyle: { color: 'rgba(232,179,75,0.06)' }
          },
          {
            value: [5, 5, 3, 2, 3],
            name: '本作《血肉拼装塔》',
            lineStyle: { color: accent, width: 2.5 },
            itemStyle: { color: accent },
            areaStyle: { color: 'rgba(69,212,200,0.14)' }
          }
        ]
      }]
    });
    window.addEventListener('resize', function() { chartD.resize(); });
  }

  // ============ 图 4: ARPDAU 基准区间 ============
  var elA = document.getElementById('chart-arpdau');
  if (elA) {
    var chartA = echarts.init(elA, null, { renderer: 'svg' });
    chartA.setOption({
      animation: false,
      tooltip: Object.assign({
        trigger: 'item',
        formatter: function(p) { return p.name + '<br/>基准区间：$' + p.value[1] + ' - $' + p.value[2]; }
      }, tooltipCfg),
      grid: { top: 30, left: 130, right: 60, bottom: 40 },
      xAxis: Object.assign({}, axisCommon, { type: 'value', name: 'USD', nameTextStyle: { color: muted } }),
      yAxis: Object.assign({}, axisCommon, {
        type: 'category', inverse: true,
        data: ['超休闲', '休闲（对标本作）', '益智', '模拟经营'],
        splitLine: { show: false }
      }),
      series: [{
        type: 'custom',
        renderItem: function(params, api) {
          var catIdx = api.value(0);
          var low = api.coord(api.value(1), catIdx);
          var high = api.coord(api.value(2), catIdx);
          var barHeight = 20;
          var rectShape = {
            x: low[0], y: low[1] - barHeight / 2,
            width: high[0] - low[0], height: barHeight
          };
          return {
            type: 'rect',
            shape: rectShape,
            style: api.style({
              fill: catIdx === 1 ? accent : (catIdx === 0 ? 'rgba(152,161,179,0.4)' : 'rgba(192,105,232,0.45)'),
              stroke: rule, lineWidth: 1
            })
          };
        },
        data: [
          { value: [0, 0.05, 0.15], name: '超休闲' },
          { value: [1, 0.10, 0.30], name: '休闲（对标本作）' },
          { value: [2, 0.15, 0.50], name: '益智' },
          { value: [3, 0.20, 0.60], name: '模拟经营' }
        ],
        label: {
          show: true, position: 'right', color: ink, fontSize: 12,
          formatter: function(p) { return '$' + p.value[1] + ' - $' + p.value[2]; }
        }
      }]
    });
    window.addEventListener('resize', function() { chartA.resize(); });
  }

  // Mermaid 初始化
  if (typeof mermaid !== 'undefined') {
    mermaid.initialize({
      startOnLoad: true,
      theme: 'dark',
      themeVariables: {
        primaryColor: '#2a3244',
        primaryTextColor: '#e9ebf1',
        primaryBorderColor: '#45d4c8',
        lineColor: '#98a1b3',
        fontSize: '13px'
      },
      securityLevel: 'loose',
      flowchart: { curve: 'basis' }
    });
  }
})();
