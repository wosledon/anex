(function () {
  'use strict';

  window.ANEX_PAGES = window.ANEX_PAGES || {};

  window.ANEX_PAGES.audit = {
    id: 'audit',
    title: '审计日志',
    html: `
        <section class="page" id="page-audit">
          <div class="page-head"><div><h1>审计日志</h1><p>记录登录、凭证轮转、授权变更、资产变更，以及工具自身上报的审批事件。</p></div><div class="page-actions"><div class="segmented"><button class="active" data-audit-filter="all">全部</button><button data-audit-filter="admin">管理操作</button><button data-audit-filter="approval">工具审批事件</button></div><button class="btn" data-toast="审计日志已导出"><svg class="icon sm"><use href="#i-download"/></svg>导出日志</button></div></div>
          <div class="status-banner"><div class="status-icon"><svg class="icon"><use href="#i-audit"/></svg></div><div><strong>审计边界</strong><p>Anex 不提供审批提交、决定或通知；工具审批事件仅作为不可篡改的审计记录采集。</p></div><div class="right"><span>来源签名校验</span><b>100% 完整</b></div></div>
          <div class="card"><div class="card-head"><div><h2>最近审计事件</h2><p>所有记录均不可篡改并保留完整审计链</p></div><span class="pill green">防篡改存储</span></div><div class="card-body flush"><table><thead><tr><th>时间</th><th>操作人 / 来源</th><th>事件</th><th>对象</th><th>结果</th><th>Trace ID</th></tr></thead><tbody>
            <tr data-audit-type="admin"><td class="muted">今天 14:32:18</td><td>林知远</td><td>更新路由规则</td><td class="mono">rule-prod-core</td><td><span class="pill green">成功</span></td><td class="mono">a81f…22c9</td></tr>
            <tr data-audit-type="admin"><td class="muted">今天 14:18:04</td><td>陈曦</td><td>发布提示词模板</td><td class="mono">prompt-code-review v3.2</td><td><span class="pill green">成功</span></td><td class="mono">77de…10b3</td></tr>
            <tr data-audit-type="admin"><td class="muted">今天 13:56:42</td><td>林知远</td><td>撤销设备会话</td><td>赵一鸣 · Windows 工作站</td><td><span class="pill green">成功</span></td><td class="mono">c092…8f11</td></tr>
            <tr data-audit-type="admin"><td class="muted">今天 13:42:09</td><td>系统</td><td>models.dev 自动同步</td><td>14 条价格更新</td><td><span class="pill green">成功</span></td><td class="mono">5d3a…77e0</td></tr>
            <tr data-audit-type="approval"><td class="muted">今天 13:20:55</td><td>周岚 · ZCode</td><td>MCP 审批事件</td><td>knowledge-server.search</td><td><span class="pill green">工具上报：批准</span></td><td class="mono">9b1e…47f0</td></tr>
            <tr data-audit-type="approval"><td class="muted">今天 12:08:31</td><td>赵一鸣 · Copilot CLI</td><td>部署审批事件</td><td>deploy-production · order-api v2.8.0</td><td><span class="pill red">工具上报：拒绝</span></td><td class="mono">8f2a…91c4</td></tr>
            <tr data-audit-type="approval"><td class="muted">今天 11:46:12</td><td>陈曦 · SQL Console</td><td>数据查询审批事件</td><td>query-production · 订单汇总</td><td><span class="pill green">工具上报：批准</span></td><td class="mono">3c7d…22a1</td></tr>
          </tbody></table></div></div>
        </section>
    `,
    init() {
      const root = document.getElementById('page-audit');

      root.addEventListener('click', event => {
        const button = event.target.closest('[data-audit-filter]');
        if (!button) return;

        button.parentElement.querySelectorAll('button').forEach(item => {
          item.classList.toggle('active', item === button);
        });

        const filter = button.dataset.auditFilter;
        root.querySelectorAll('tbody tr[data-audit-type]').forEach(row => {
          row.classList.toggle('hidden', filter !== 'all' && row.dataset.auditType !== filter);
        });
      });
    }
  };
})();
