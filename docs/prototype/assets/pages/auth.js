(function () {
  'use strict';

  window.ANEX_PAGES = window.ANEX_PAGES || {};

  window.ANEX_PAGES.auth = {
    id: 'auth',
    title: '登录与设备',
    html: `
        <section class="page" id="page-auth">
          <div class="page-head"><div><h1>登录与设备</h1><p>员工通过公司统一身份登录，使用短期凭证并自动轮转续期。</p></div><div class="page-actions"><button class="btn" data-toast="已导出当前登录设备清单"><svg class="icon sm"><use href="#i-download"/></svg>导出清单</button></div></div>
          <div class="flow-grid">
            <div class="card flow-card"><div class="step-icon"><svg class="icon"><use href="#i-code"/></svg></div><h3>Code CLI</h3><p>设备授权码 + PKCE，适合终端和无浏览器环境。</p><svg class="icon sm arrow"><use href="#i-chevron"/></svg></div>
            <div class="card flow-card"><div class="step-icon"><svg class="icon"><use href="#i-grid"/></svg></div><h3>桌面 Agent</h3><p>授权码 + PKCE + 本地回拨，凭证保存到系统凭据库。</p><svg class="icon sm arrow"><use href="#i-chevron"/></svg></div>
            <div class="card flow-card"><div class="step-icon"><svg class="icon"><use href="#i-refresh"/></svg></div><h3>自动轮转续期</h3><p>Access Token 15 分钟，Refresh Token 8 小时，轮转并检测重放。</p><svg class="icon sm arrow"><use href="#i-chevron"/></svg></div>
          </div>
          <div class="grid-2">
            <div class="card"><div class="card-head"><div><h2>活跃设备与会话</h2><p>当前登录 86 台设备</p></div><span class="pill green">轮转正常</span></div><div class="card-body flush"><table id="sessions-table"><thead><tr><th>员工</th><th>客户端</th><th>设备</th><th>组织</th><th>最近活动</th><th>状态</th><th></th></tr></thead><tbody>
              <tr><td><div class="cell-main"><div class="mini-avatar">陈</div><div><strong>陈曦</strong><span>chenxi@xinghe.example</span></div></div></td><td>Code CLI</td><td>MacBook Pro · 工作区 A</td><td>交易平台组</td><td class="muted">刚刚</td><td><span class="pill green">活跃</span></td><td><button class="btn sm danger revoke-session">撤销</button></td></tr>
              <tr><td><div class="cell-main"><div class="mini-avatar">周</div><div><strong>周岚</strong><span>zhoulan@xinghe.example</span></div></div></td><td>桌面 Agent</td><td>Windows 工作站</td><td>智能客服组</td><td class="muted">2 分钟前</td><td><span class="pill green">活跃</span></td><td><button class="btn sm danger revoke-session">撤销</button></td></tr>
              <tr><td><div class="cell-main"><div class="mini-avatar">赵</div><div><strong>赵一鸣</strong><span>zhaoyiming@xinghe.example</span></div></div></td><td>IDE 插件</td><td>开发机 · VS Code</td><td>基础架构组</td><td class="muted">18 分钟前</td><td><span class="pill green">活跃</span></td><td><button class="btn sm danger revoke-session">撤销</button></td></tr>
              <tr><td><div class="cell-main"><div class="mini-avatar">林</div><div><strong>林雨桐</strong><span>linyutong@xinghe.example</span></div></div></td><td>Code CLI</td><td>Linux 服务器</td><td>共享财务组</td><td class="muted">1 小时前</td><td><span class="pill gray">空闲</span></td><td><button class="btn sm danger revoke-session">撤销</button></td></tr>
            </tbody></table></div></div>
            <div class="card"><div class="card-head"><div><h2>凭证安全状态</h2><p>最近 24 小时</p></div><svg class="icon" style="color:var(--accent)"><use href="#i-shield"/></svg></div><div class="card-body"><div class="summary-row"><span>自动续期次数</span><b>12,842</b></div><div class="summary-row"><span>检测到重放</span><b style="color:var(--green)">0</b></div><div class="summary-row"><span>强制撤销会话</span><b>2</b></div><div class="summary-row"><span>登录失败</span><b style="color:var(--amber)">7</b></div><div class="summary-row"><span>MFA 覆盖率</span><b>100%</b></div><div class="notice">员工侧不保存、不复制、不下发长期 API Key。所有调用均使用绑定员工、组织和设备的短期访问令牌。</div></div></div>
          </div>
        </section>
    `,
    init(ctx) {
      const { toast } = ctx;
      const root = document.getElementById('page-auth');

      root.addEventListener('click', event => {
        const button = event.target.closest('.revoke-session');
        if (!button) return;

        const row = button.closest('tr');
        const status = row.querySelector('.pill');
        status.className = 'pill red';
        status.textContent = '已撤销';
        button.remove();
        toast('设备会话已撤销，相关访问凭证立即失效');
      });
    }
  };
})();
