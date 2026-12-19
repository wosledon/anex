(function () {
  'use strict';

  window.ANEX_PAGES = window.ANEX_PAGES || {};

  window.ANEX_PAGES.cost = {
    id: 'cost',
    title: '成本与预算',
    html: `
        <section class="page" id="page-cost">
          <div class="page-head"><div><h1>成本与预算</h1><p>按实时价格和实际用量即时估算，费用归集到企业组织架构。</p></div><div class="page-actions"><div class="segmented"><button class="active">本月</button><button>上月</button></div><button class="btn" data-toast="成本报表已导出"><svg class="icon sm"><use href="#i-download"/></svg>导出报表</button></div></div>
          <div class="budget-grid">
            <div class="card budget-card"><div class="top"><span>研发中心</span><span class="pill green">正常</span></div><div class="amount">¥86,420 <small>/ ¥220,000</small></div><div class="progress"><i style="width:39.3%"></i></div><div class="foot"><span>已使用 39.3%</span><span>剩余 ¥133,580</span></div></div>
            <div class="card budget-card warn"><div class="top"><span>客户体验中心</span><span class="pill amber">接近阈值</span></div><div class="amount">¥72,180 <small>/ ¥90,000</small></div><div class="progress"><i style="width:80.2%"></i></div><div class="foot"><span>已使用 80.2%</span><span>剩余 ¥17,820</span></div></div>
            <div class="card budget-card danger"><div class="top"><span>采购中心</span><span class="pill red">已超预算</span></div><div class="amount">¥64,920 <small>/ ¥60,000</small></div><div class="progress"><i style="width:100%"></i></div><div class="foot"><span>已使用 108.2%</span><span>超出 ¥4,920</span></div></div>
          </div>
          <div class="grid-2">
            <div class="card"><div class="card-head"><div><h2>组织成本分布</h2><p>本月实时预估</p></div><button class="link-btn" data-toast="组织成本明细已打开">查看明细</button></div><div class="card-body"><div class="cost-bars">
              <div class="cost-bar-row"><span>研发中心</span><div class="cost-bar-track"><i style="width:92%"></i></div><b>¥86,420</b></div>
              <div class="cost-bar-row"><span>客户体验中心</span><div class="cost-bar-track"><i style="width:77%"></i></div><b>¥72,180</b></div>
              <div class="cost-bar-row"><span>采购中心</span><div class="cost-bar-track"><i style="width:69%"></i></div><b>¥64,920</b></div>
              <div class="cost-bar-row"><span>财务中心</span><div class="cost-bar-track"><i style="width:42%"></i></div><b>¥38,600</b></div>
              <div class="cost-bar-row"><span>人力行政中心</span><div class="cost-bar-track"><i style="width:24%"></i></div><b>¥21,340</b></div>
            </div></div></div>
            <div class="card"><div class="card-head"><div><h2>成本洞察</h2><p>实时估算与异常检测</p></div><svg class="icon" style="color:var(--accent)"><use href="#i-wallet"/></svg></div><div class="card-body"><div class="summary-row"><span>今日预估成本</span><b>¥12,840</b></div><div class="summary-row"><span>较昨日</span><b style="color:var(--green)">↓ 4.2%</b></div><div class="summary-row"><span>缓存节省</span><b>¥3,120</b></div><div class="summary-row"><span>高成本模型</span><b>gpt-5.2 · 46%</b></div><div class="summary-row"><span>异常增长</span><b style="color:var(--amber)">采购中心 +18.6%</b></div><div class="notice">采购中心今日 Token 消耗高于过去 7 日均值 18.6%，建议检查供应商风险分析任务。</div></div></div>
          </div>
        </section>
    `,
    init() {}
  };
})();
