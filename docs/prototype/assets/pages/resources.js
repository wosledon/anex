(function () {
  'use strict';

  window.ANEX_PAGES = window.ANEX_PAGES || {};

  window.ANEX_PAGES.resources = {
    id: 'resources',
    title: '智能体资产',
    html: `
        <section class="page" id="page-resources">
          <div class="page-head"><div><h1>智能体资产</h1><p>记录员工实际使用了什么，识别可沉淀为企业资产的能力。</p></div><div class="page-actions"><button class="btn" data-toast="资产使用报告已导出"><svg class="icon sm"><use href="#i-download"/></svg>导出分析</button></div></div>
          <div class="segmented asset-tabs" role="tablist" aria-label="智能体资产视图"><button class="active" data-asset-tab="insight" role="tab" aria-selected="true">使用洞察</button><button data-asset-tab="assets" role="tab" aria-selected="false">企业资产</button></div>
          <div class="asset-panel" data-asset-panel="insight">
          <div class="resource-stats">
            <div class="card resource-stat"><div class="label">观测到的资源</div><div class="value">42</div><div class="bar"><i style="width:78%"></i></div></div>
            <div class="card resource-stat"><div class="label">近 7 天活跃资源</div><div class="value">31</div><div class="bar"><i style="width:66%"></i></div></div>
            <div class="card resource-stat"><div class="label">资产候选</div><div class="value">6</div><div class="bar"><i style="width:52%"></i></div></div>
            <div class="card resource-stat"><div class="label">企业资产</div><div class="value">18</div><div class="bar"><i style="width:61%"></i></div></div>
          </div>
          <div class="status-banner"><div class="status-icon"><svg class="icon"><use href="#i-server"/></svg></div><div><strong>使用事件实时生成观测条目</strong><p>系统自动去重、分类并评估复用潜力；是否转为企业资产由企业治理决策。</p></div><div class="right"><span><i class="pulse"></i>实时接收使用事件</span><b>最近更新 1 分钟前</b></div></div>
          <div class="card" style="margin-bottom:18px"><div class="card-head"><div><h2>资产候选</h2><p>跨组织使用、稳定性和复用潜力评分较高</p></div><span class="pill blue">系统推荐</span></div><div class="card-body"><div class="candidate-grid">
            <div class="candidate-card"><div class="candidate-top"><span class="candidate-logo teal"><svg class="icon sm"><use href="#i-code"/></svg></span><div><strong>代码审查提示词</strong><span>6 个组织 · 1,284 次调用</span></div><b>92</b></div><p>成功率 98.6%，已被 6 个团队独立使用，适合沉淀为组织级资产。</p><button class="btn btn-sm" data-promote="代码审查提示词">转为企业资产</button></div>
            <div class="candidate-card"><div class="candidate-top"><span class="candidate-logo blue"><svg class="icon sm"><use href="#i-code"/></svg></span><div><strong>数据库迁移 SKILL</strong><span>3 个组织 · 326 次调用</span></div><b>87</b></div><p>成功率 96.9%，可覆盖财务中心和采购中心的历史系统治理。</p><button class="btn btn-sm" data-promote="数据库迁移 SKILL">转为企业资产</button></div>
            <div class="candidate-card"><div class="candidate-top"><span class="candidate-logo amber"><svg class="icon sm"><use href="#i-server"/></svg></span><div><strong>企业知识库 MCP</strong><span>4 个组织 · 2,104 次调用</span></div><b>78</b></div><p>使用范围广，但失败率 8.8%，建议先完成权限与超时治理再资产化。</p><button class="btn btn-sm" data-promote="企业知识库 MCP">转为企业资产</button></div>
          </div></div></div>
          <div class="card" style="margin-bottom:18px"><div class="card-head"><div><h2>观测资源与使用情况</h2><p>按组织、负责人、类型和状态查看员工实际使用情况</p></div><div class="right filter-tabs"><button class="active" data-filter="all">全部</button><button data-filter="prompt">提示词</button><button data-filter="skill">SKILL</button><button data-filter="tool">工具</button><button data-filter="mcp">MCP</button></div></div><div class="card-body flush"><table id="resources-table"><thead><tr><th>资源</th><th>类型</th><th>负责人 / 组织</th><th>版本</th><th>今日调用</th><th>成功率</th><th>状态</th></tr></thead><tbody>
              <tr data-type="prompt"><td><div class="cell-main"><div class="mini-avatar" style="background:#e6f5f2;color:#0f766e"><svg class="icon sm"><use href="#i-spark"/></svg></div><div><strong>代码审查提示词</strong><span>prompt-code-review</span></div></div></td><td>提示词</td><td>陈曦 / 交易平台组</td><td class="mono">v3.2</td><td>1,284</td><td><span class="trend-up">98.6%</span></td><td><span class="pill green">已发布</span></td></tr>
              <tr data-type="skill"><td><div class="cell-main"><div class="mini-avatar" style="background:#eaf1ff;color:#1d4ed8"><svg class="icon sm"><use href="#i-code"/></svg></div><div><strong>数据库迁移 SKILL</strong><span>skill-db-migration</span></div></div></td><td>SKILL</td><td>赵一鸣 / 基础架构组</td><td class="mono">v2.1</td><td>326</td><td><span class="trend-up">96.9%</span></td><td><span class="pill green">已发布</span></td></tr>
              <tr data-type="mcp"><td><div class="cell-main"><div class="mini-avatar" style="background:#f0eafa;color:#7c3aed"><svg class="icon sm"><use href="#i-server"/></svg></div><div><strong>企业知识库 MCP</strong><span>mcp-knowledge-server</span></div></div></td><td>MCP</td><td>周岚 / 智能客服组</td><td class="mono">v1.8</td><td>2,104</td><td><span class="trend-down">91.2%</span></td><td><span class="pill green">已发布</span></td></tr>
              <tr data-type="tool"><td><div class="cell-main"><div class="mini-avatar" style="background:#fff4df;color:#b45309"><svg class="icon sm"><use href="#i-tool"/></svg></div><div><strong>SQL Console</strong><span>tool-sql-console</span></div></div></td><td>工具</td><td>陈曦 / 交易平台组</td><td class="mono">v4.0</td><td>684</td><td><span class="trend-up">99.4%</span></td><td><span class="pill amber">审计中</span></td></tr>
              <tr data-type="skill"><td><div class="cell-main"><div class="mini-avatar" style="background:#eaf1ff;color:#1d4ed8"><svg class="icon sm"><use href="#i-code"/></svg></div><div><strong>测试用例生成 SKILL</strong><span>skill-testcase-generator</span></div></div></td><td>SKILL</td><td>孙可 / 交易平台组</td><td class="mono">v1.4</td><td>912</td><td><span class="trend-up">97.8%</span></td><td><span class="pill green">已发布</span></td></tr>
            </tbody></table></div></div>
          <div class="pain-grid">
            <div class="card pain-card red"><span class="tag">重复建设</span><h3>提示词模板重复</h3><p>发现 17 组语义相似的代码审查提示词，分布在 6 个组织。</p><div class="metric">17 组</div></div>
            <div class="card pain-card"><span class="tag">成功率低</span><h3>知识库 MCP 调用失败</h3><p>最近 7 天失败率 8.8%，主要集中在检索超时和权限不足。</p><div class="metric">8.8%</div></div>
            <div class="card pain-card blue"><span class="tag">复用机会</span><h3>SKILL 跨组织复用</h3><p>数据库迁移 SKILL 可复用至财务中心和采购中心的历史系统治理。</p><div class="metric">3 个组织</div></div>
          </div>
          </div>
          <div class="asset-panel" data-asset-panel="assets" hidden>
            <div class="card"><div class="card-head"><div><h2>企业资产</h2><p>已完成资产化治理，具备负责人、版本、共享范围和生命周期</p></div><span class="pill green">18 个资产</span></div><div class="card-body flush"><table><thead><tr><th>资产</th><th>类型</th><th>负责人 / 组织</th><th>版本</th><th>共享范围</th><th>今日调用</th><th>状态</th></tr></thead><tbody id="assets-table-body">
              <tr><td><div class="cell-main"><div class="mini-avatar" style="background:#e6f5f2;color:#0f766e"><svg class="icon sm"><use href="#i-spark"/></svg></div><div><strong>企业代码审查规范</strong><span>asset-code-review</span></div></div></td><td>提示词</td><td>陈曦 / 交易平台组</td><td class="mono">v3.2</td><td>研发中心</td><td>1,284</td><td><span class="pill green">已发布</span></td></tr>
              <tr><td><div class="cell-main"><div class="mini-avatar" style="background:#eaf1ff;color:#1d4ed8"><svg class="icon sm"><use href="#i-code"/></svg></div><div><strong>数据库迁移 SKILL</strong><span>asset-db-migration</span></div></div></td><td>SKILL</td><td>赵一鸣 / 基础架构组</td><td class="mono">v2.1</td><td>全企业</td><td>326</td><td><span class="pill green">已发布</span></td></tr>
              <tr><td><div class="cell-main"><div class="mini-avatar" style="background:#fff4df;color:#b45309"><svg class="icon sm"><use href="#i-tool"/></svg></div><div><strong>SQL Console</strong><span>asset-sql-console</span></div></div></td><td>工具</td><td>陈曦 / 交易平台组</td><td class="mono">v4.0</td><td>交易平台组</td><td>684</td><td><span class="pill amber">灰度中</span></td></tr>
            </tbody></table></div></div>
          </div>
          <div class="modal-backdrop" id="asset-modal" role="dialog" aria-modal="true" aria-labelledby="asset-modal-title">
            <div class="modal">
              <div class="modal-head"><svg class="icon" style="color:var(--accent)"><use href="#i-spark"/></svg><h2 id="asset-modal-title">转为企业资产</h2><button class="icon-btn" data-overlay-close aria-label="关闭"><svg class="icon"><use href="#i-close"/></svg></button></div>
              <div class="modal-body">
                <div class="notice" id="asset-modal-name">资产：代码审查提示词</div>
                <div class="form-grid">
                  <div class="field"><label>负责人 / 组织</label><select id="asset-org"><option>研发中心</option><option>交易平台组</option><option>基础架构组</option><option>智能客服组</option><option>全企业</option></select></div>
                  <div class="field"><label>共享范围</label><select id="asset-scope"><option>所在组织</option><option>研发中心</option><option>全企业</option></select></div>
                  <div class="field full"><label>资产版本</label><input id="asset-version" value="v1.0" /></div>
                </div>
                <div class="summary-row"><span>资产化后</span><b>进入企业资产目录，可授权、发布、停用和迁移</b></div>
              </div>
              <div class="modal-foot"><button class="btn" data-overlay-close>取消</button><button class="btn primary" id="confirm-promote">确认资产化</button></div>
            </div>
          </div>
        </section>
    `,
    init(ctx) {
      const { toast } = ctx;
      const root = document.getElementById('page-resources');
      const assetModal = root.querySelector('#asset-modal');

      function switchAssetTab(tab) {
        root.querySelectorAll('[data-asset-tab]').forEach(button => {
          const active = button.dataset.assetTab === tab;
          button.classList.toggle('active', active);
          button.setAttribute('aria-selected', String(active));
        });
        root.querySelectorAll('[data-asset-panel]').forEach(panel => {
          panel.hidden = panel.dataset.assetPanel !== tab;
        });
      }

      function openAssetModal(name) {
        root.querySelector('#asset-modal-name').textContent = '资产：' + name;
        root.querySelector('#asset-version').value = 'v1.0';
        assetModal.classList.add('open');
      }

      root.addEventListener('click', event => {
        const tabButton = event.target.closest('[data-asset-tab]');
        if (tabButton) {
          switchAssetTab(tabButton.dataset.assetTab);
          return;
        }

        const promoteButton = event.target.closest('[data-promote]');
        if (promoteButton) {
          openAssetModal(promoteButton.dataset.promote);
          return;
        }

        const filterButton = event.target.closest('[data-filter]');
        if (filterButton) {
          filterButton.parentElement.querySelectorAll('button').forEach(item => {
            item.classList.toggle('active', item === filterButton);
          });
          const filter = filterButton.dataset.filter;
          root.querySelectorAll('#resources-table tbody tr').forEach(row => {
            row.classList.toggle('hidden', filter !== 'all' && row.dataset.type !== filter);
          });
          return;
        }

        if (event.target.closest('#confirm-promote')) {
          const name = root.querySelector('#asset-modal-name').textContent.replace('资产：', '');
          const org = root.querySelector('#asset-org').value;
          const scope = root.querySelector('#asset-scope').value;
          const version = root.querySelector('#asset-version').value.trim() || 'v1.0';
          const row = document.createElement('tr');
          row.innerHTML = `<td><div class="cell-main"><div class="mini-avatar" style="background:#e6f5f2;color:#0f766e"><svg class="icon sm"><use href="#i-spark"/></svg></div><div><strong></strong><span>asset-${Date.now()}</span></div></div></td><td>提示词</td><td></td><td class="mono"></td><td></td><td>0</td><td><span class="pill green">已入库</span></td>`;
          row.querySelector('strong').textContent = name;
          row.children[2].textContent = org;
          row.querySelector('.mono').textContent = version;
          row.children[4].textContent = scope;
          root.querySelector('#assets-table-body').appendChild(row);
          assetModal.classList.remove('open');
          switchAssetTab('assets');
          toast('已资产化：' + name);
        }
      });

      assetModal.addEventListener('click', event => {
        if (event.target === assetModal) assetModal.classList.remove('open');
      });
    }
  };
})();
