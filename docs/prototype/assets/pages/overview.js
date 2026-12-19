(function () {
  'use strict';

  window.ANEX_PAGES = window.ANEX_PAGES || {};

  window.ANEX_PAGES.overview = {
    id: 'overview',
    title: '运行总览',
    html: `
        <section class="page" id="page-overview">
          <div class="page-head">
            <div><h1>运行总览</h1><p>掌握企业 AI 流量、资源使用、审批审计和实时成本。</p></div>
            <div class="page-actions">
              <div class="segmented" data-range><button class="active">今天</button><button>近 7 天</button><button>近 30 天</button></div>
              <button class="btn" data-toast="报表已生成，正在下载"><svg class="icon sm"><use href="#i-download"/></svg>导出报表</button>
            </div>
          </div>

          <div class="status-banner">
            <div class="status-icon"><svg class="icon"><use href="#i-shield"/></svg></div>
            <div><strong>所有核心服务运行正常</strong><p>OpenAI、Anthropic 和私有模型集群健康，凭证轮转与事件上报正常。</p></div>
            <div class="right"><span>最近检查 10 秒前</span><b>今日 1,284 条审批事件</b></div>
          </div>

          <div class="kpi-grid">
            <div class="kpi"><div class="kpi-label"><svg class="icon sm"><use href="#i-activity"/></svg>今日请求</div><div class="kpi-value">128,430</div><div class="kpi-foot"><span class="trend-up">↑ 12.8%</span> 较昨日同期</div></div>
            <div class="kpi"><div class="kpi-label"><svg class="icon sm"><use href="#i-users"/></svg>活跃员工</div><div class="kpi-value">326</div><div class="kpi-foot"><span class="trend-up">↑ 18</span> 今日新增 24 人</div></div>
            <div class="kpi"><div class="kpi-label"><svg class="icon sm"><use href="#i-spark"/></svg>Token 消耗</div><div class="kpi-value">48.2<small>M</small></div><div class="kpi-foot"><span class="trend-up">↑ 8.4%</span> 缓存命中率 31.6%</div></div>
            <div class="kpi"><div class="kpi-label"><svg class="icon sm"><use href="#i-wallet"/></svg>实时预估成本</div><div class="kpi-value">¥12,840</div><div class="kpi-foot"><span class="trend-down">↓ 4.2%</span> 预算使用 64.2%</div></div>
          </div>

          <div class="grid-2">
            <div class="card">
              <div class="card-head"><div><h2>AI 请求趋势</h2><p>请求量与平均首 Token 延迟</p></div><div class="right"><span class="pill green">P95 1.8s</span><button class="link-btn" data-toast="已打开请求趋势详情">查看详情<svg class="icon sm"><use href="#i-chevron"/></svg></button></div></div>
              <div class="card-body">
                <div class="chart-wrap">
                  <svg viewBox="0 0 720 230" preserveAspectRatio="none" role="img" aria-label="请求趋势图">
                    <defs><linearGradient id="area" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#0f766e" stop-opacity=".22"/><stop offset="1" stop-color="#0f766e" stop-opacity="0"/></linearGradient></defs>
                    <g stroke="#e7edf1" stroke-width="1"><path d="M40 25H700M40 70H700M40 115H700M40 160H700M40 205H700"/></g>
                    <g fill="#8a9aa8" font-size="10" font-family="Segoe UI"><text x="4" y="29">12k</text><text x="8" y="74">9k</text><text x="8" y="119">6k</text><text x="8" y="164">3k</text><text x="14" y="209">0</text><text x="40" y="225">00:00</text><text x="175" y="225">04:00</text><text x="310" y="225">08:00</text><text x="445" y="225">12:00</text><text x="580" y="225">16:00</text><text x="675" y="225">20:00</text></g>
                    <path d="M40 186 L95 174 L150 181 L205 145 L260 155 L315 122 L370 136 L425 96 L480 108 L535 73 L590 88 L645 54 L700 66 L700 205 L40 205 Z" fill="url(#area)"/>
                    <path d="M40 186 L95 174 L150 181 L205 145 L260 155 L315 122 L370 136 L425 96 L480 108 L535 73 L590 88 L645 54 L700 66" fill="none" stroke="#0f766e" stroke-width="3" stroke-linecap="round" stroke-linejoin="round"/>
                    <path d="M40 198 L95 191 L150 194 L205 178 L260 183 L315 166 L370 174 L425 154 L480 162 L535 143 L590 151 L645 132 L700 139" fill="none" stroke="#f59e0b" stroke-width="2" stroke-dasharray="5 5" stroke-linecap="round"/>
                    <circle cx="645" cy="54" r="5" fill="#0f766e" stroke="#fff" stroke-width="3"/>
                  </svg>
                </div>
                <div class="chart-legend"><span><i class="legend-dot" style="background:#0f766e"></i>请求量</span><span><i class="legend-dot" style="background:#f59e0b"></i>首 Token 延迟</span></div>
              </div>
            </div>

            <div class="card">
              <div class="card-head"><div><h2>实际上游调用分布</h2><p>按成功请求的最终供应商统计</p></div><button class="link-btn" data-page-link="models">模型目录<svg class="icon sm"><use href="#i-chevron"/></svg></button></div>
              <div class="card-body">
                <div class="donut-row">
                  <div class="donut"><div class="donut-center"><strong>128k</strong><span>总请求</span></div></div>
                  <div class="donut-legend">
                    <div><i class="legend-dot" style="background:#0f766e"></i>OpenAI<b>46%</b></div>
                    <div><i class="legend-dot" style="background:#2563eb"></i>Anthropic<b>26%</b></div>
                    <div><i class="legend-dot" style="background:#d97706"></i>私有模型<b>17%</b></div>
                    <div><i class="legend-dot" style="background:#94a3b8"></i>其他兼容<b>11%</b></div>
                  </div>
                </div>
                <div class="provider-strip">
                  <div class="provider-mini"><div class="provider-logo">O</div><div><strong>OpenAI</strong><span>延迟 1.2s</span></div><i class="health-dot"></i></div>
                  <div class="provider-mini"><div class="provider-logo anthropic">A</div><div><strong>Anthropic</strong><span>延迟 1.6s</span></div><i class="health-dot"></i></div>
                  <div class="provider-mini"><div class="provider-logo custom">P</div><div><strong>私有模型</strong><span>延迟 0.8s</span></div><i class="health-dot"></i></div>
                </div>
              </div>
            </div>
          </div>

          <div class="grid-equal">
            <div class="card">
              <div class="card-head"><div><h2>审批事件概览</h2><p>按工具自身上报事件汇总</p></div><button class="link-btn" data-page-link="approvals">审计明细<svg class="icon sm"><use href="#i-chevron"/></svg></button></div>
              <div class="card-body">
                <div class="mini-metrics">
                  <div class="mini-metric"><span>今日事件</span><b>1,284</b></div>
                  <div class="mini-metric"><span>工具上报批准</span><b style="color:var(--green)">1,266</b></div>
                  <div class="mini-metric"><span>工具上报拒绝</span><b style="color:var(--red)">12</b></div>
                  <div class="mini-metric"><span>超时 / 撤销</span><b style="color:var(--amber)">6<small> / 0</small></b></div>
                </div>
                <div class="cost-bars">
                  <div class="cost-bar-row"><span>Copilot CLI</span><div class="cost-bar-track"><i style="width:46%"></i></div><b>46%</b></div>
                  <div class="cost-bar-row"><span>ZCode</span><div class="cost-bar-track"><i style="width:32%"></i></div><b>32%</b></div>
                  <div class="cost-bar-row"><span>SQL Console</span><div class="cost-bar-track"><i style="width:18%"></i></div><b>18%</b></div>
                  <div class="cost-bar-row"><span>其他工具</span><div class="cost-bar-track"><i style="width:4%"></i></div><b>4%</b></div>
                </div>
                <div class="notice">首页只展示聚合数据，员工级审批事件在审计页面按权限查询。</div>
              </div>
            </div>

            <div class="card">
              <div class="card-head"><div><h2>组织活跃度</h2><p>按组织节点汇总今日活跃员工</p></div><button class="link-btn" data-page-link="organization">组织详情<svg class="icon sm"><use href="#i-chevron"/></svg></button></div>
              <div class="card-body">
                <div class="cost-bars">
                  <div class="cost-bar-row"><span>研发中心</span><div class="cost-bar-track"><i style="width:78%"></i></div><b>126 人</b></div>
                  <div class="cost-bar-row"><span>客户体验中心</span><div class="cost-bar-track"><i style="width:64%"></i></div><b>88 人</b></div>
                  <div class="cost-bar-row"><span>财务中心</span><div class="cost-bar-track"><i style="width:42%"></i></div><b>56 人</b></div>
                  <div class="cost-bar-row"><span>采购中心</span><div class="cost-bar-track"><i style="width:31%"></i></div><b>42 人</b></div>
                  <div class="cost-bar-row"><span>人力行政中心</span><div class="cost-bar-track"><i style="width:24%"></i></div><b>32 人</b></div>
                </div>
                <div class="notice">工作区和项目上下文按组织聚合展示，个人明细仅在授权页面查看。</div>
              </div>
            </div>
          </div>
        </section>
    `,
    init(ctx) {
      const { toast } = ctx;
      const root = document.getElementById('page-overview');

      root.addEventListener('click', event => {
        const button = event.target.closest('[data-range] button');
        if (!button) return;
        button.parentElement.querySelectorAll('button').forEach(item => {
          item.classList.toggle('active', item === button);
        });
        toast('已切换统计范围：' + button.textContent);
      });
    }
  };
})();
