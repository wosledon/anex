(function () {
  'use strict';

  window.ANEX_PAGES = window.ANEX_PAGES || {};

  window.ANEX_PAGES.routing = {
    id: 'routing',
    title: '路由 DAG',
    html: `
        <section class="page routing-page" id="page-routing">
          <div class="card dag-card">
            <div class="dag-canvas-wrap">
              <div class="dag-canvas" id="dag-canvas">
                <div class="dag-workspace-header">
                  <div class="routing-title"><h1>路由 DAG</h1><p>Anex 网关 → 对外模型 → 策略/条件 → 供应商/实际模型</p></div>
                  <div class="dag-page-actions"><span class="pill green">已发布</span><button class="btn" data-open-sim><svg class="icon sm"><use href="#i-activity"/></svg>模拟请求</button><button class="btn" data-toast="DAG 校验通过：无环、权重合法、上游健康"><svg class="icon sm"><use href="#i-check"/></svg>校验 DAG</button><button class="btn primary" data-toast="路由 DAG 已发布"><svg class="icon sm"><use href="#i-check"/></svg>发布 DAG</button></div>
                </div>
                <div class="dag-kpi-overlay">
                  <div class="kpi-grid">
                    <div class="kpi"><div class="kpi-label">对外模型</div><div class="kpi-value">3</div><div class="kpi-foot">Anex 统一入口</div></div>
                    <div class="kpi"><div class="kpi-label">策略节点</div><div class="kpi-value">3</div><div class="kpi-foot">加权 / 组织条件 / 优先级</div></div>
                    <div class="kpi"><div class="kpi-label">健康候选上游</div><div class="kpi-value">9<small> / 9</small></div><div class="kpi-foot">全部正常</div></div>
                    <div class="kpi"><div class="kpi-label">路由成功率</div><div class="kpi-value">99.2<small>%</small></div><div class="kpi-foot">今日故障转移 18 次</div></div>
                  </div>
                </div>
                <div class="dag-toolbar"><button class="btn sm" id="add-model-node"><svg class="icon sm"><use href="#i-plus"/></svg>添加模型</button><button class="btn sm" id="add-strategy-node"><svg class="icon sm"><use href="#i-plus"/></svg>添加策略</button><button class="btn sm" id="add-supplier-node"><svg class="icon sm"><use href="#i-plus"/></svg>添加供应商</button><span class="toolbar-sep"></span><button class="btn sm" data-toast="DAG 已自动布局"><svg class="icon sm"><use href="#i-grid"/></svg>自动布局</button><button class="btn sm" data-toast="缩放比例：100%"><svg class="icon sm"><use href="#i-search"/></svg>100%</button></div>
                <div class="dag-column-label gateway">Anex 网关</div>
                <div class="dag-column-label model">对外模型</div>
                <div class="dag-column-label strategy">策略 / 条件</div>
                <div class="dag-column-label supplier">供应商 / 实际模型</div>
                <svg class="dag-edges" id="dag-edges" viewBox="0 0 1000 860" preserveAspectRatio="none"></svg>
                <div id="dag-nodes"></div>
                <div class="dag-canvas-footer">
                  <div class="dag-legend"><span><i class="legend-dot" style="background:#0f766e"></i>Anex 入口</span><span><i class="legend-dot" style="background:#2563eb"></i>对外模型</span><span><i class="legend-dot" style="background:#7c3aed"></i>策略 / 条件</span><span><i class="legend-dot" style="background:#d97706"></i>供应商 / 模型</span><span style="margin-left:auto">点击节点查看选中状态</span></div>
                  <div class="dag-reliability"><div><span>自动重试</span><b>最多 2 次</b></div><div><span>超时</span><b>5s / 15s / 120s</b></div><div><span>熔断</span><b>错误率 &gt; 5%</b></div><div><span>优雅降级</span><b>备用 → 缓存 → 错误</b></div><div><span>调用方感知</span><b>无感知</b></div></div>
                </div>
              </div>
            </div>
          </div>

          <div class="modal-backdrop" id="route-sim-modal" role="dialog" aria-modal="true" aria-labelledby="route-sim-title">
            <div class="modal wide">
              <div class="modal-head"><svg class="icon" style="color:var(--accent)"><use href="#i-route"/></svg><h2 id="route-sim-title">路由模拟器</h2><button class="icon-btn" id="close-route-sim" data-overlay-close aria-label="关闭"><svg class="icon"><use href="#i-close"/></svg></button></div>
              <div class="modal-body">
                <div class="form-grid">
                  <div class="field"><label>对外模型</label><select id="sim-model"><option>deepseek-v4-flash</option><option>company-default</option><option>code-model</option></select></div>
                  <div class="field"><label>员工组织</label><select id="sim-org"><option>交易平台组</option><option>智能客服组</option><option>基础架构组</option><option>共享财务组</option><option>其他组织</option></select></div>
                  <div class="field full"><label>请求标签</label><input id="sim-tags" placeholder="例如：critical, coding, batch" /></div>
                </div>
                <div id="sim-result" class="notice" style="margin-top:16px">选择条件后点击“运行模拟”，预览 DAG 命中路径和最终上游。</div>
              </div>
              <div class="modal-foot"><button class="btn" id="close-route-sim-footer">关闭</button><button class="btn primary" id="run-sim">运行模拟</button></div>
            </div>
          </div>
        </section>
    `,
    init(ctx) {
      const { toast, escapeHtml } = ctx;
      const root = document.getElementById('page-routing');
      const canvas = root.querySelector('#dag-canvas');
      const nodesHost = root.querySelector('#dag-nodes');
      const edgesHost = root.querySelector('#dag-edges');
      const routeSimModal = root.querySelector('#route-sim-modal');
      const simResult = root.querySelector('#sim-result');

      const dagGroups = [
        {
          id: 'deepseek', name: 'deepseek-v4-flash', strategy: '加权负载均衡', strategyMeta: '40 / 35 / 25',
          suppliers: [
            { name: '供应商 A', model: 'deepseek-v4-flash', weight: '40%', logo: 'A', tone: 'custom', meta: '健康 · 1.2s' },
            { name: '供应商 B', model: 'deepseek-v4-flash', weight: '35%', logo: 'B', tone: 'anthropic', meta: '健康 · 1.5s' },
            { name: '供应商 C', model: 'deepseek-v4-flash', weight: '25%', logo: 'C', tone: '', meta: '健康 · 1.1s' }
          ]
        },
        {
          id: 'company', name: 'company-default', strategy: '组织条件分支', strategyMeta: '按员工组织节点命中',
          suppliers: [
            { name: '交易平台组', model: '企业私有模型 / qwen3-coder', weight: '条件', logo: '交易', tone: 'custom', meta: '主上游' },
            { name: '智能客服组', model: 'Anthropic / claude-sonnet-5', weight: '条件', logo: '客服', tone: 'anthropic', meta: '主上游' },
            { name: '其他组织', model: 'OpenAI / gpt-5-mini', weight: '默认', logo: '其他', tone: '', meta: '默认分支' }
          ]
        },
        {
          id: 'code', name: 'code-model', strategy: '优先级故障转移', strategyMeta: 'P0 → P1 → P2',
          suppliers: [
            { name: '企业私有模型', model: 'qwen3-coder', weight: 'P0', logo: 'P', tone: 'custom', meta: '代码主上游' },
            { name: 'Anthropic', model: 'claude-sonnet-5', weight: 'P1', logo: 'A', tone: 'anthropic', meta: '第一备用' },
            { name: 'OpenAI', model: 'gpt-5-mini', weight: 'P2', logo: 'O', tone: '', meta: '第二备用' }
          ]
        }
      ];

      let selectedGroupId = 'deepseek';
      let nodeSequence = 1;

      function renderDag() {
        const top = 254;
        const width = Math.max(canvas.clientWidth || 1120, 1100);
        const pad = 28;
        const gatewayLeft = pad;
        const modelLeft = pad + (width - pad * 2) * 0.24;
        const strategyLeft = pad + (width - pad * 2) * 0.48;
        const supplierLeft = pad + (width - pad * 2) * 0.72;
        const supplierGap = 94;
        const groupGap = 36;
        let cursor = top;
        const layouts = [];

        dagGroups.forEach(group => {
          const groupHeight = group.suppliers.length * supplierGap + groupGap;
          const centerY = cursor + groupHeight / 2;
          layouts.push({ group, centerY, supplierYs: group.suppliers.map((_, i) => cursor + i * supplierGap + 8) });
          cursor += groupHeight;
        });

        const height = cursor + 180;
        const gatewayY = height / 2 - 44;
        canvas.style.height = height + 'px';
        edgesHost.setAttribute('viewBox', `0 0 ${width} ${height}`);
        root.querySelector('.dag-column-label.gateway').style.left = gatewayLeft + 'px';
        root.querySelector('.dag-column-label.model').style.left = modelLeft + 'px';
        root.querySelector('.dag-column-label.strategy').style.left = strategyLeft + 'px';
        root.querySelector('.dag-column-label.supplier').style.left = supplierLeft + 'px';

        const gatewayNode = `
          <button class="dag-node gateway selected" data-node-kind="gateway">
            <div class="node-type">Anex 网关</div>
            <div class="node-title"><div class="brand-mark"><svg viewBox="0 0 24 24" fill="none" stroke="white" stroke-width="1.8"><circle cx="6" cy="6" r="2.3"/><circle cx="18" cy="6" r="2.3"/><circle cx="12" cy="18" r="2.3"/><path d="M8.3 6h7.4M7.2 8l3.6 7.8M16.8 8l-3.6 7.8"/></svg></div>Anex</div>
            <div class="node-meta">企业内网 AI 管理网关<span class="pill green">运行中</span></div>
          </button>`;

        const groupNodes = layouts.map(({ group, centerY, supplierYs }) => `
          <button class="dag-node model" style="top:${centerY - 42}px;left:${modelLeft}px" data-node-kind="model" data-group-id="${escapeHtml(group.id)}">
            <div class="node-type">对外模型</div>
            <div class="node-title"><svg class="icon sm"><use href="#i-cube"/></svg>${escapeHtml(group.name)}</div>
            <div class="node-meta">调用方统一入口<span class="pill blue">启用</span></div>
          </button>
          <button class="dag-node strategy" style="top:${centerY - 42}px;left:${strategyLeft}px" data-node-kind="strategy" data-group-id="${escapeHtml(group.id)}">
            <div class="node-type">策略 / 条件</div>
            <div class="node-title"><svg class="icon sm"><use href="#i-route"/></svg>${escapeHtml(group.strategy)}</div>
            <div class="node-meta">${escapeHtml(group.strategyMeta)}</div>
          </button>
          ${group.suppliers.map((supplier, i) => `
            <button class="dag-node supplier" style="top:${supplierYs[i]}px;left:${supplierLeft}px" data-node-kind="supplier" data-group-id="${escapeHtml(group.id)}" data-index="${i}">
              <div class="node-type">供应商 / 实际模型</div>
              <div class="node-title"><div class="provider-logo ${escapeHtml(supplier.tone)}">${escapeHtml(supplier.logo)}</div>${escapeHtml(supplier.name)}<span class="node-weight">${escapeHtml(supplier.weight)}</span></div>
              <div class="node-meta">${escapeHtml(supplier.model)}<i class="health-dot small"></i><span>${escapeHtml(supplier.meta)}</span></div>
            </button>`).join('')}`).join('');

        nodesHost.innerHTML = gatewayNode + groupNodes;
        nodesHost.querySelector('.dag-node.gateway').style.top = gatewayY + 'px';
        nodesHost.querySelector('.dag-node.gateway').style.left = gatewayLeft + 'px';

        const edgeMarkup = [];
        layouts.forEach(({ group, centerY, supplierYs }) => {
          const gatewayRight = gatewayLeft + 170;
          const modelRight = modelLeft + 180;
          const strategyRight = strategyLeft + 180;
          const branchX = (strategyRight + supplierLeft) / 2;
          edgeMarkup.push(`<path d="M${gatewayRight} ${gatewayY + 44} C${gatewayRight + 30} ${gatewayY + 44}, ${modelLeft - 30} ${centerY}, ${modelLeft} ${centerY}" marker-end="url(#dag-arrow)"/>`);
          edgeMarkup.push(`<path d="M${modelRight} ${centerY} C${modelRight + 30} ${centerY}, ${strategyLeft - 30} ${centerY}, ${strategyLeft} ${centerY}" class="active" marker-end="url(#dag-arrow)"/>`);
          supplierYs.forEach((y, i) => {
            const targetY = y + 42;
            const supplier = group.suppliers[i];
            edgeMarkup.push(`<path d="M${strategyRight} ${centerY} C${branchX} ${centerY}, ${branchX} ${targetY}, ${supplierLeft} ${targetY}" marker-end="url(#dag-arrow)"/>`);
            edgeMarkup.push(`<text x="${branchX}" y="${(centerY + targetY) / 2 - 5}" text-anchor="middle">${escapeHtml(supplier.weight)}</text>`);
          });
        });

        edgesHost.innerHTML = `<defs><marker id="dag-arrow" markerWidth="8" markerHeight="8" refX="7" refY="4" orient="auto"><path d="M0,0 L8,4 L0,8 Z" fill="#8aa4b5"/></marker></defs>${edgeMarkup.join('')}`;
      }

      function closeRouteSim() {
        routeSimModal.classList.remove('open');
      }

      function runSimulation() {
        const model = root.querySelector('#sim-model').value;
        const org = root.querySelector('#sim-org').value;
        const tags = root.querySelector('#sim-tags').value.trim();
        const group = dagGroups.find(item => item.name === model) || dagGroups[0];
        let picked = group.suppliers[0];

        if (group.id === 'deepseek') picked = group.suppliers[Math.floor(Math.random() * group.suppliers.length)];
        if (group.id === 'company') picked = group.suppliers[org === '交易平台组' ? 0 : org === '智能客服组' ? 1 : 2];
        if (group.id === 'code') picked = group.suppliers[tags.includes('critical') ? 0 : 1];

        const path = `Anex → ${group.name} → ${group.strategy} → ${picked.name}`;
        simResult.innerHTML = `<strong style="color:var(--accent)">模拟命中路径</strong><div class="mono" style="margin-top:7px">${escapeHtml(path)}</div><div class="summary-row" style="margin-top:10px"><span>最终上游</span><b>${escapeHtml(picked.model)}</b></div><div class="summary-row"><span>权重 / 条件</span><b>${escapeHtml(picked.weight)}</b></div><div class="summary-row"><span>请求组织</span><b>${escapeHtml(org)}</b></div><div class="summary-row"><span>请求标签</span><b>${escapeHtml(tags) || '无'}</b></div>`;
      }

      root.addEventListener('click', event => {
        const node = event.target.closest('#dag-nodes .dag-node');
        if (node) {
          nodesHost.querySelectorAll('.dag-node').forEach(item => item.classList.remove('selected'));
          node.classList.add('selected');
          const groupId = node.dataset.groupId;
          if (groupId) selectedGroupId = groupId;
          return;
        }

        if (event.target.closest('#add-model-node')) {
          const id = 'model-' + nodeSequence++;
          dagGroups.push({ id, name: 'new-model', strategy: '加权负载均衡', strategyMeta: '100%', suppliers: [{ name: '新供应商', model: 'new-model', weight: '100%', logo: 'N', tone: 'custom', meta: '待配置' }] });
          selectedGroupId = id;
          renderDag();
          toast('已添加对外模型节点，并自动创建策略和供应商节点');
          return;
        }

        if (event.target.closest('#add-strategy-node')) {
          const group = dagGroups.find(item => item.id === selectedGroupId) || dagGroups[0];
          const strategies = ['加权负载均衡', '组织条件分支', '优先级故障转移', '最低成本路由'];
          group.strategy = strategies[(strategies.indexOf(group.strategy) + 1) % strategies.length];
          group.strategyMeta = '已切换策略';
          renderDag();
          toast('已切换策略节点：' + group.strategy);
          return;
        }

        if (event.target.closest('#add-supplier-node')) {
          const group = dagGroups.find(item => item.id === selectedGroupId) || dagGroups[0];
          group.suppliers.push({ name: '新供应商 ' + (group.suppliers.length + 1), model: group.name, weight: '10%', logo: 'N', tone: 'custom', meta: '待配置' });
          renderDag();
          toast('已向 ' + group.name + ' 添加供应商节点');
          return;
        }

        if (event.target.closest('[data-open-sim]')) {
          routeSimModal.classList.add('open');
          return;
        }

        if (event.target.closest('#close-route-sim') || event.target.closest('#close-route-sim-footer')) {
          closeRouteSim();
          return;
        }

        if (event.target.closest('#run-sim')) runSimulation();
      });

      routeSimModal.addEventListener('click', event => {
        if (event.target === routeSimModal) closeRouteSim();
      });

      let resizeTimer;
      window.addEventListener('resize', () => {
        clearTimeout(resizeTimer);
        resizeTimer = setTimeout(renderDag, 120);
      });

      renderDag();
    }
  };
})();
