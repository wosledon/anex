(function () {
  'use strict';

  window.ANEX_PAGES = window.ANEX_PAGES || {};

  window.ANEX_PAGES.organization = {
    id: 'organization',
    title: '组织与用户',
    html: `
        <section class="page" id="page-organization">
          <div class="page-head"><div><h1>组织与用户</h1><p>资源归属、权限继承、配额和成本均以企业组织架构为准。</p></div><div class="page-actions" data-tree-actions><button class="btn" id="sync-org"><svg class="icon sm"><use href="#i-refresh"/></svg>API 同步</button><button class="btn primary" data-toast="组织节点创建表单已打开"><svg class="icon sm"><use href="#i-plus"/></svg>新增节点</button></div></div>
          <div class="segmented org-tabs" role="tablist" aria-label="组织与用户">
            <button class="active" data-org-tab="tree" role="tab" aria-selected="true">组织架构</button>
            <button data-org-tab="users" role="tab" aria-selected="false">用户管理</button>
          </div>
          <div class="org-panel" data-org-panel="tree">
          <div class="org-layout">
            <div class="card"><div class="card-head"><div><h2>企业组织树</h2><p>企业组织 · 1,286 名员工</p></div><button class="link-btn" data-toast="组织树已展开">展开全部</button></div><div class="card-body org-tree">
              <div class="tree-row active"><svg class="icon sm"><use href="#i-org"/></svg>企业组织<span class="count">1,286</span></div>
              <div class="tree-row tree-indent-1"><svg class="icon sm"><use href="#i-org"/></svg>研发中心<span class="count">486</span></div>
              <div class="tree-row tree-indent-2"><svg class="icon sm"><use href="#i-org"/></svg>交易平台组<span class="count">126</span></div>
              <div class="tree-row tree-indent-2"><svg class="icon sm"><use href="#i-org"/></svg>智能客服组<span class="count">88</span></div>
              <div class="tree-row tree-indent-2"><svg class="icon sm"><use href="#i-org"/></svg>基础架构组<span class="count">74</span></div>
              <div class="tree-row tree-indent-1"><svg class="icon sm"><use href="#i-org"/></svg>客户体验中心<span class="count">198</span></div>
              <div class="tree-row tree-indent-1"><svg class="icon sm"><use href="#i-org"/></svg>财务中心<span class="count">142</span></div>
              <div class="tree-row tree-indent-2"><svg class="icon sm"><use href="#i-org"/></svg>共享财务组<span class="count">56</span></div>
              <div class="tree-row tree-indent-1"><svg class="icon sm"><use href="#i-org"/></svg>采购中心<span class="count">164</span></div>
              <div class="tree-row tree-indent-1"><svg class="icon sm"><use href="#i-org"/></svg>人力行政中心<span class="count">296</span></div>
            </div></div>
            <div>
              <div class="card" style="margin-bottom:18px"><div class="card-head"><div><h2>研发中心 / 交易平台组</h2><p>组织节点负责人：陈曦 · 状态正常</p></div><button class="btn sm" data-toast="组织节点编辑表单已打开">编辑</button></div><div class="card-body">
                <div class="detail-grid"><div class="detail-item"><span>成员</span><b>126</b></div><div class="detail-item"><span>今日 Token</span><b>12.8M</b></div><div class="detail-item"><span>今日预估成本</span><b>¥3,420</b></div></div>
                <dl class="info-list"><dt>继承策略</dt><dd>研发中心模型权限、预算和安全策略</dd><dt>可用模型</dt><dd>gpt-5.2、claude-sonnet-5、qwen3-coder、gpt-5-mini</dd><dt>月度预算</dt><dd>¥120,000 · 已使用 42.6%</dd><dt>资源归属</dt><dd>登录会话、提示词、SKILL、工具和 MCP 按本节点归属</dd></dl>
              </div></div>
              <div class="card"><div class="card-head"><div><h2>最近同步任务</h2><p>来自企业 HR API</p></div><span class="pill green">同步正常</span></div><div class="card-body flush"><table><thead><tr><th>任务</th><th>触发方式</th><th>变更</th><th>时间</th><th>状态</th></tr></thead><tbody><tr><td class="mono">sync-20261220-0800</td><td>定时</td><td>+3 员工 / 1 节点调整</td><td class="muted">今天 08:00</td><td><span class="pill green">成功</span></td></tr><tr><td class="mono">sync-20261219-0800</td><td>定时</td><td>+2 员工</td><td class="muted">昨天 08:00</td><td><span class="pill green">成功</span></td></tr><tr><td class="mono">sync-20261218-1532</td><td>手动</td><td>无变更</td><td class="muted">12 月 18 日</td><td><span class="pill green">成功</span></td></tr></tbody></table></div></div>
            </div>
          </div>
          </div>
          <div class="org-panel" data-org-panel="users" hidden>
            <div class="card">
              <div class="card-head"><div><h2>用户管理</h2><p>企业组织 · 1,286 名员工 · 1,274 个账号正常</p></div><button class="btn sm" data-toast="用户列表已导出"><svg class="icon sm"><use href="#i-download"/></svg>导出</button></div>
              <div class="card-body">
                <div class="user-filters">
                  <div class="field"><label>搜索用户</label><input id="user-search" placeholder="姓名、邮箱或账号" /></div>
                  <div class="field"><label>组织节点</label><select id="user-org"><option value="">全部组织</option><option>研发中心</option><option>交易平台组</option><option>智能客服组</option><option>基础架构组</option><option>客户体验中心</option><option>财务中心</option><option>采购中心</option><option>人力行政中心</option></select></div>
                  <div class="field"><label>角色</label><select id="user-role"><option value="">全部角色</option><option>组织节点管理员</option><option>员工用户</option><option>平台管理员</option></select></div>
                  <div class="field"><label>状态</label><select id="user-status"><option value="">全部状态</option><option value="active">正常</option><option value="disabled">已禁用</option><option value="invited">待激活</option></select></div>
                  <div class="field"><label>&nbsp;</label><button class="btn" id="reset-user-filter"><svg class="icon sm"><use href="#i-refresh"/></svg>重置</button></div>
                </div>
                <div class="card-body flush" style="padding:0 0 18px">
                  <table><thead><tr><th>用户</th><th>所属组织</th><th>角色</th><th>状态</th><th>最近登录</th><th>操作</th></tr></thead><tbody id="user-table-body"></tbody></table>
                </div>
              </div>
            </div>
          </div>
        </section>
    `,
    init(ctx) {
      const { toast, escapeHtml } = ctx;
      const root = document.getElementById('page-organization');

      const users = [
        { name: '陈曦', email: 'chenxi@example.com', account: 'chenxi', org: '交易平台组', role: '组织节点管理员', status: 'active', lastLogin: '今天 09:42' },
        { name: '林知远', email: 'linzy@example.com', account: 'linzy', org: '研发中心', role: '平台管理员', status: 'active', lastLogin: '今天 09:15' },
        { name: '周雨', email: 'zhouyu@example.com', account: 'zhouyu', org: '智能客服组', role: '组织节点管理员', status: 'active', lastLogin: '今天 08:56' },
        { name: '王诚', email: 'wangcheng@example.com', account: 'wangcheng', org: '基础架构组', role: '员工用户', status: 'active', lastLogin: '今天 08:31' },
        { name: '赵敏', email: 'zhaomin@example.com', account: 'zhaomin', org: '客户体验中心', role: '员工用户', status: 'disabled', lastLogin: '12 月 18 日' },
        { name: '刘洋', email: 'liuyang@example.com', account: 'liuyang', org: '财务中心', role: '组织节点管理员', status: 'active', lastLogin: '昨天 18:20' },
        { name: '孙悦', email: 'sunyue@example.com', account: 'sunyue', org: '采购中心', role: '员工用户', status: 'invited', lastLogin: '从未登录' },
        { name: '吴凡', email: 'wufan@example.com', account: 'wufan', org: '人力行政中心', role: '员工用户', status: 'active', lastLogin: '昨天 16:08' },
        { name: '郑雪', email: 'zhengxue@example.com', account: 'zhengxue', org: '交易平台组', role: '员工用户', status: 'active', lastLogin: '12 月 17 日' },
        { name: '何军', email: 'hejun@example.com', account: 'hejun', org: '研发中心', role: '员工用户', status: 'disabled', lastLogin: '12 月 16 日' }
      ];

      const statusMeta = {
        active: { label: '正常', className: 'green' },
        disabled: { label: '已禁用', className: 'red' },
        invited: { label: '待激活', className: 'amber' }
      };

      function renderUsers() {
        const search = root.querySelector('#user-search').value.trim().toLowerCase();
        const org = root.querySelector('#user-org').value;
        const role = root.querySelector('#user-role').value;
        const status = root.querySelector('#user-status').value;
        const filtered = users.filter(user => {
          const matchesSearch = !search || [user.name, user.email, user.account].some(value => value.toLowerCase().includes(search));
          return matchesSearch && (!org || user.org === org) && (!role || user.role === role) && (!status || user.status === status);
        });
        const body = root.querySelector('#user-table-body');

        if (!filtered.length) {
          body.innerHTML = '<tr><td colspan="6" class="muted" style="text-align:center;padding:32px">没有匹配的用户</td></tr>';
          return;
        }

        body.innerHTML = filtered.map(user => {
          const meta = statusMeta[user.status];
          const action = user.status === 'active' ? 'disable' : 'enable';
          const actionLabel = user.status === 'active' ? '禁用' : '启用';
          return `<tr>
            <td><div class="cell-main"><span class="mini-avatar">${escapeHtml(user.name.slice(-2))}</span><div><strong>${escapeHtml(user.name)}</strong><span>${escapeHtml(user.email)} · ${escapeHtml(user.account)}</span></div></div></td>
            <td>${escapeHtml(user.org)}</td>
            <td>${escapeHtml(user.role)}</td>
            <td><span class="pill ${meta.className}">${meta.label}</span></td>
            <td class="muted">${escapeHtml(user.lastLogin)}</td>
            <td><div class="table-actions"><button class="btn sm" data-user-action="${action}" data-user-account="${escapeHtml(user.account)}">${actionLabel}</button></div></td>
          </tr>`;
        }).join('');
      }

      function switchOrgTab(tab) {
        root.querySelectorAll('[data-org-tab]').forEach(button => {
          const active = button.dataset.orgTab === tab;
          button.classList.toggle('active', active);
          button.setAttribute('aria-selected', String(active));
        });
        root.querySelectorAll('[data-org-panel]').forEach(panel => {
          panel.hidden = panel.dataset.orgPanel !== tab;
        });
        root.querySelector('[data-tree-actions]').hidden = tab !== 'tree';
      }

      root.addEventListener('click', event => {
        const tabButton = event.target.closest('[data-org-tab]');
        if (tabButton) {
          switchOrgTab(tabButton.dataset.orgTab);
          return;
        }

        const syncButton = event.target.closest('#sync-org');
        if (syncButton) {
          if (syncButton.disabled) return;
          syncButton.disabled = true;
          syncButton.innerHTML = '<svg class="icon sm"><use href="#i-refresh"/></svg>正在同步…';
          setTimeout(() => {
            syncButton.disabled = false;
            syncButton.innerHTML = '<svg class="icon sm"><use href="#i-refresh"/></svg>API 同步';
            toast('组织架构同步完成：新增 3 名员工，调整 1 个节点');
          }, 800);
          return;
        }

        const userAction = event.target.closest('[data-user-action]');
        if (userAction) {
          const user = users.find(item => item.account === userAction.dataset.userAccount);
          if (!user) return;
          user.status = user.status === 'active' ? 'disabled' : 'active';
          renderUsers();
          toast(user.status === 'active' ? '已启用账号：' + user.name : '已禁用账号：' + user.name);
        }
      });

      root.querySelector('#user-search').addEventListener('input', renderUsers);
      root.querySelector('#user-org').addEventListener('change', renderUsers);
      root.querySelector('#user-role').addEventListener('change', renderUsers);
      root.querySelector('#user-status').addEventListener('change', renderUsers);
      root.querySelector('#reset-user-filter').addEventListener('click', () => {
        root.querySelector('#user-search').value = '';
        root.querySelector('#user-org').value = '';
        root.querySelector('#user-role').value = '';
        root.querySelector('#user-status').value = '';
        renderUsers();
      });

      renderUsers();
    }
  };
})();
