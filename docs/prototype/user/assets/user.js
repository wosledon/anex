(function () {
  'use strict';

  const loginView = document.getElementById('login-view');
  const authView = document.getElementById('auth-view');
  const userApp = document.getElementById('user-app');
  const toast = document.getElementById('toast');
  const viewName = document.getElementById('view-name');

  const viewNames = {
    dashboard: '概览',
    models: '模型中心',
    routing: '路由 DAG',
    suppliers: '供应商配置',
    usage: '使用记录',
    quota: '配额与费用',
    devices: '登录设备',
    help: '接入与帮助'
  };

  let toastTimer;

  function escapeHtml(value) {
    return String(value).replace(/[&<>"']/g, character => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[character]));
  }

  function showToast(message) {
    toast.textContent = message;
    toast.hidden = false;
    clearTimeout(toastTimer);
    toastTimer = setTimeout(() => {
      toast.hidden = true;
    }, 2400);
  }

  function switchStep(step) {
    document.getElementById('sso-step').hidden = step !== 'sso';
    document.getElementById('mfa-step').hidden = step !== 'mfa';
    document.getElementById('consent-step').hidden = step !== 'consent';
    const steps = document.querySelectorAll('#auth-steps span');
    const activeIndex = { sso: 0, mfa: 1, consent: 2 }[step];
    steps.forEach((item, index) => item.classList.toggle('active', index === activeIndex));
  }

  function switchView(view) {
    if (view !== 'models' && personalModelModal && personalModelModal.classList.contains('open')) closePersonalModel();
    document.querySelectorAll('.view').forEach(section => section.classList.toggle('active', section.id === 'view-' + view));
    document.querySelectorAll('.nav-item').forEach(button => button.classList.toggle('active', button.dataset.view === view));
    viewName.textContent = viewNames[view];
    if (view === 'routing') setTimeout(renderRouteDag, 0);
  }

  function enterApp() {
    loginView.hidden = true;
    authView.hidden = true;
    userApp.hidden = false;
    closePersonalModel();
    switchView('dashboard');
  }

  function logout() {
    userApp.hidden = true;
    authView.hidden = true;
    loginView.hidden = false;
    document.getElementById('mfa-code').value = '';
    showToast('已退出登录，短期凭证已失效');
  }

  document.getElementById('start-login').addEventListener('click', () => {
    loginView.hidden = true;
    authView.hidden = false;
    switchStep('sso');
  });

  document.getElementById('to-mfa').addEventListener('click', () => switchStep('mfa'));

  document.getElementById('verify-mfa').addEventListener('click', () => {
    const code = document.getElementById('mfa-code').value.trim();
    if (code.length !== 6) {
      showToast('请输入 6 位动态验证码');
      return;
    }
    switchStep('consent');
  });

  document.getElementById('mfa-code').addEventListener('keydown', event => {
    if (event.key === 'Enter') document.getElementById('verify-mfa').click();
  });

  document.getElementById('accept-auth').addEventListener('click', enterApp);
  document.getElementById('reject-auth').addEventListener('click', logout);
  document.getElementById('logout').addEventListener('click', logout);

  document.querySelectorAll('.nav-item').forEach(button => {
    button.addEventListener('click', () => switchView(button.dataset.view));
  });

  document.querySelectorAll('[data-go]').forEach(button => {
    button.addEventListener('click', () => switchView(button.dataset.go));
  });

  document.querySelectorAll('[data-toast]').forEach(button => {
    button.addEventListener('click', () => showToast(button.dataset.toast));
  });

  const personalModelModal = document.getElementById('personal-model-modal');
  let editingRouteId = null;
  let personalRoutes = [
    { id: 'route-1', name: '我的代码助手', slug: 'my-code-assistant', strategy: '优先级故障转移', primary: '企业默认供应商 · company-default', backup: '企业默认供应商 · code-model', status: '启用' },
    { id: 'route-2', name: '我的写作助手', slug: 'my-writing-assistant', strategy: '最低成本路由', primary: '企业默认供应商 · deepseek-v4-flash', backup: '', status: '启用' }
  ];
  let selectedRouteId = personalRoutes[0] ? personalRoutes[0].id : null;
  let personalSuppliers = [
    { id: 'company-default', name: '企业默认供应商', protocol: 'OpenAI 兼容', endpoint: 'https://ai.corp.example/v1', auth: '平台托管', models: ['company-default', 'code-model', 'deepseek-v4-flash', 'claude-sonnet-5'], status: '启用', company: true }
  ];
  let editingSupplierId = null;

  function renderPersonalRoutes() {
    if (!personalRoutes.some(route => route.id === selectedRouteId)) {
      selectedRouteId = personalRoutes[0] ? personalRoutes[0].id : null;
    }
    document.getElementById('mine-count').textContent = personalRoutes.length;
    renderRouteDag();
    renderRouteSelection();
  }

  function renderRouteDag() {
    const stage = document.getElementById('route-dag-stage');
    const nodesHost = document.getElementById('route-dag-nodes');
    const edgesHost = document.getElementById('route-dag-edges');
    const metrics = document.getElementById('route-dag-metrics');
    const empty = document.getElementById('route-dag-empty');
    const width = Math.max(stage.clientWidth || 800, 800);
    const modelLeft = 20;
    const modelWidth = 200;
    const strategyLeft = Math.round(width * 0.38);
    const strategyWidth = 200;
    const supplierLeft = Math.round(width * 0.70);
    const supplierWidth = Math.min(230, width - supplierLeft - 20);
    const startY = 112;
    const rowHeight = 142;
    const suppliers = Array.from(new Set(personalRoutes.flatMap(route => route.primary ? [route.primary] : []).concat(personalRoutes.map(route => route.backup).filter(Boolean))));
    metrics.innerHTML = `<div><strong>${personalRoutes.length}</strong><span>个人路由</span></div><div><strong>${personalRoutes.filter(route => route.status === '启用').length}</strong><span>已启用</span></div><div><strong>${suppliers.length}</strong><span>授权上游</span></div>`;
    nodesHost.innerHTML = '';
    edgesHost.innerHTML = '';
    empty.hidden = personalRoutes.length > 0;
    stage.style.height = Math.max(320, startY + personalRoutes.length * rowHeight + 92) + 'px';

    const marker = `<defs><marker id="employee-dag-arrow" markerWidth="8" markerHeight="8" refX="7" refY="4" orient="auto"><path d="M0 0 L8 4 L0 8 Z" fill="#8aa4b5"/></marker></defs>`;
    const edges = [];
    const nodes = [];

    personalRoutes.forEach((route, index) => {
      const id = route.id;
      const y = startY + index * rowHeight;
      const primaryY = route.backup ? y + 8 : y + 35;
      const backupY = y + 62;
      const selectedClass = route.id === selectedRouteId ? ' selected' : '';
      nodes.push(`<button class="route-dag-node model${selectedClass}" data-route-id="${escapeHtml(id)}" style="left:${modelLeft}px;top:${y}px;width:${modelWidth}px"><span class="node-type">个人模型</span><strong class="node-title">${escapeHtml(route.name)}</strong><span class="node-meta"><span class="pill ${route.status === '启用' ? 'green' : 'gray'}">${escapeHtml(route.status)}</span>${escapeHtml(route.slug)}</span></button>`);
      nodes.push(`<button class="route-dag-node strategy${selectedClass}" data-route-id="${escapeHtml(id)}" style="left:${strategyLeft}px;top:${y}px;width:${strategyWidth}px"><span class="node-type">路由策略</span><strong class="node-title">${escapeHtml(route.strategy)}</strong><span class="node-meta">无组织条件</span></button>`);
      nodes.push(`<button class="route-dag-node supplier${selectedClass}" data-route-id="${escapeHtml(id)}" style="left:${supplierLeft}px;top:${primaryY}px;width:${supplierWidth}px"><span class="node-type">主供应商</span><strong class="node-title">${escapeHtml(route.primary)}</strong><span class="node-meta">平台托管凭据</span></button>`);
      if (route.backup) {
        nodes.push(`<button class="route-dag-node supplier backup${selectedClass}" data-route-id="${escapeHtml(id)}" style="left:${supplierLeft}px;top:${backupY}px;width:${supplierWidth}px"><span class="node-type">备用供应商</span><strong class="node-title">${escapeHtml(route.backup)}</strong><span class="node-meta">故障时接管</span></button>`);
      }

      const modelRight = modelLeft + modelWidth;
      const strategyRight = strategyLeft + strategyWidth;
      const branchX = (strategyRight + supplierLeft) / 2;
      edges.push(`<path d="M${modelRight} ${y + 35} C${modelRight + 28} ${y + 35}, ${strategyLeft - 28} ${y + 35}, ${strategyLeft} ${y + 35}" marker-end="url(#employee-dag-arrow)"/>`);
      edges.push(`<path d="M${strategyRight} ${y + 35} C${branchX} ${y + 35}, ${branchX} ${primaryY + 35}, ${supplierLeft} ${primaryY + 35}" marker-end="url(#employee-dag-arrow)"/>`);
      if (route.backup) {
        edges.push(`<path d="M${strategyRight} ${y + 35} C${branchX} ${y + 35}, ${branchX} ${backupY + 35}, ${supplierLeft} ${backupY + 35}" marker-end="url(#employee-dag-arrow)"/>`);
      }
    });

    nodesHost.innerHTML = nodes.join('');
    edgesHost.innerHTML = marker + edges.join('');
  }

  function renderRouteSelection() {
    const route = personalRoutes.find(item => item.id === selectedRouteId);
    const empty = document.getElementById('route-selection-empty');
    const detail = document.getElementById('route-selection-detail');
    empty.hidden = Boolean(route);
    detail.hidden = !route;
    if (!route) return;
    document.getElementById('selected-route-name').textContent = route.name;
    document.getElementById('selected-route-slug').textContent = route.slug;
    document.getElementById('selected-route-strategy').textContent = route.strategy;
    document.getElementById('selected-route-primary').textContent = route.primary;
    document.getElementById('selected-route-backup').textContent = route.backup || '无';
    document.getElementById('toggle-selected-route').textContent = route.status === '启用' ? '停用' : '启用';
  }

  function supplierOptions() {
    return personalSuppliers.flatMap(supplier => supplier.models.map(model => ({ label: supplier.name + ' · ' + model + (supplier.status === '启用' ? '' : '（停用）'), value: supplier.name + ' · ' + model, disabled: supplier.status !== '启用' })));
  }

  function fillSupplierOptions(selectedValue) {
    const options = supplierOptions();
    const supplierSelect = document.getElementById('personal-supplier');
    const backupSelect = document.getElementById('personal-backup');
    supplierSelect.innerHTML = options.map(option => `<option value="${escapeHtml(option.value)}" ${option.disabled ? 'disabled' : ''}>${escapeHtml(option.label)}</option>`).join('');
    backupSelect.innerHTML = '<option value="无备用">无备用</option>' + options.map(option => `<option value="${escapeHtml(option.value)}" ${option.disabled ? 'disabled' : ''}>${escapeHtml(option.label)}</option>`).join('');
    if (selectedValue && options.some(option => option.value === selectedValue)) {
      supplierSelect.value = selectedValue;
    } else if (options.length) {
      supplierSelect.value = options[0].value;
    }
    if (selectedValue && selectedValue !== '无备用' && options.some(option => option.value === selectedValue)) {
      backupSelect.value = selectedValue;
    } else {
      backupSelect.value = '无备用';
    }
  }

  function renderEmployeeSuppliers() {
    const list = document.getElementById('employee-supplier-list');
    const models = Array.from(new Set(personalSuppliers.filter(supplier => supplier.status === '启用').flatMap(supplier => supplier.models)));
    list.innerHTML = personalSuppliers.map(supplier => `
      <article class="employee-supplier-card ${supplier.company ? 'company' : ''}">
        <div class="employee-supplier-head">
          <div class="employee-supplier-title"><strong>${escapeHtml(supplier.name)}</strong><span>${supplier.company ? '企业默认供应商' : '个人供应商'}</span></div>
          <span class="pill ${supplier.status === '启用' ? 'green' : 'gray'}">${escapeHtml(supplier.status)}</span>
        </div>
        <div class="employee-supplier-meta"><span>${escapeHtml(supplier.protocol)}</span><span class="mono">${escapeHtml(supplier.endpoint)}</span><span>${escapeHtml(supplier.auth)}</span></div>
        <div class="tags">${supplier.models.map(model => `<span>${escapeHtml(model)}</span>`).join('')}</div>
        <div class="employee-supplier-actions">
          ${supplier.company ? '<span class="pill blue">公司提供 · 不可删除</span>' : `<button class="btn btn-sm" data-supplier-action="toggle" data-supplier-id="">${supplier.status === '启用' ? '停用' : '启用'}</button><button class="btn btn-sm" data-supplier-action="edit" data-supplier-id="">编辑</button><button class="btn btn-sm" data-supplier-action="test" data-supplier-id="">测试连接</button><button class="btn btn-sm danger" data-supplier-action="delete" data-supplier-id="">删除</button>`}
        </div>
      </article>
    `).join('');
    list.querySelectorAll('.employee-supplier-card').forEach((card, index) => {
      const item = personalSuppliers[index];
      card.querySelectorAll('[data-supplier-id]').forEach(button => button.dataset.supplierId = item.id);
    });
    document.getElementById('personal-supplier-count').innerHTML = personalSuppliers.filter(supplier => !supplier.company).length + ' <small>个</small>';
    document.getElementById('supplier-model-count').innerHTML = models.length + ' <small>个</small>';
    document.getElementById('model-supplier-count').textContent = personalSuppliers.filter(supplier => supplier.status === '启用').length;
  }

  function openSupplierModal(supplier) {
    editingSupplierId = supplier ? supplier.id : null;
    document.getElementById('supplier-modal-title').textContent = supplier ? '编辑个人供应商' : '添加个人供应商';
    document.getElementById('supplier-name').value = supplier ? supplier.name : '';
    document.getElementById('supplier-protocol').value = supplier ? supplier.protocol : 'OpenAI 兼容';
    document.getElementById('supplier-endpoint').value = supplier ? supplier.endpoint : '';
    document.getElementById('supplier-auth').value = supplier ? supplier.auth : 'Bearer Token';
    document.getElementById('supplier-credential').value = '';
    document.getElementById('supplier-models').value = supplier ? supplier.models.join(', ') : '';
    document.getElementById('supplier-status').value = supplier ? supplier.status : '启用';
    document.getElementById('supplier-modal').classList.add('open');
  }

  function closeSupplierModal() {
    document.getElementById('supplier-modal').classList.remove('open');
    editingSupplierId = null;
  }

  function openPersonalModel(route) {
    editingRouteId = route ? route.id : null;
    document.getElementById('personal-model-name').value = route ? route.name : '';
    document.getElementById('personal-strategy').value = route ? route.strategy : '优先级故障转移';
    document.getElementById('personal-status').value = route ? route.status : '启用';
    fillSupplierOptions(route ? route.primary : '企业默认供应商 · company-default');
    if (route && route.backup) document.getElementById('personal-backup').value = route.backup;
    document.getElementById('personal-model-title').textContent = route ? '编辑个人路由' : '新建个人路由';
    document.getElementById('save-personal-model').textContent = route ? '保存路由' : '创建路由';
    personalModelModal.classList.add('open');
  }

  function closePersonalModel() {
    personalModelModal.classList.remove('open');
    editingRouteId = null;
  }

  document.getElementById('create-route-from-dag').addEventListener('click', () => openPersonalModel());
  document.getElementById('rerender-route-dag').addEventListener('click', renderRouteDag);

  document.getElementById('route-dag-nodes').addEventListener('click', event => {
    const node = event.target.closest('.route-dag-node');
    if (!node) return;
    selectedRouteId = node.dataset.routeId;
    document.querySelectorAll('.route-dag-node').forEach(item => item.classList.toggle('selected', item.dataset.routeId === selectedRouteId));
    renderRouteSelection();
  });

  let dagResizeTimer;
  window.addEventListener('resize', () => {
    clearTimeout(dagResizeTimer);
    dagResizeTimer = setTimeout(() => {
      if (document.getElementById('view-routing').classList.contains('active')) renderRouteDag();
    }, 120);
  });

  function editSelectedRoute() {
    const route = personalRoutes.find(item => item.id === selectedRouteId);
    if (route) openPersonalModel(route);
  }

  function deleteSelectedRoute() {
    const route = personalRoutes.find(item => item.id === selectedRouteId);
    if (!route) return;
    personalRoutes = personalRoutes.filter(item => item.id !== route.id);
    selectedRouteId = personalRoutes[0] ? personalRoutes[0].id : null;
    renderPersonalRoutes();
    showToast('已删除个人路由：' + route.name);
  }

  function toggleSelectedRoute() {
    const route = personalRoutes.find(item => item.id === selectedRouteId);
    if (!route) return;
    route.status = route.status === '启用' ? '停用' : '启用';
    renderPersonalRoutes();
    showToast(route.name + ' 已' + (route.status === '启用' ? '启用' : '停用'));
  }

  document.getElementById('edit-selected-route').addEventListener('click', editSelectedRoute);
  document.getElementById('edit-selected-route-bottom').addEventListener('click', editSelectedRoute);
  document.getElementById('delete-selected-route').addEventListener('click', deleteSelectedRoute);
  document.getElementById('delete-selected-route-bottom').addEventListener('click', deleteSelectedRoute);
  document.getElementById('toggle-selected-route').addEventListener('click', toggleSelectedRoute);

  document.getElementById('add-personal-supplier').addEventListener('click', () => openSupplierModal());
  document.getElementById('test-personal-supplier').addEventListener('click', () => showToast('供应商连接测试通过，模型协议校验正常'));
  document.getElementById('supplier-modal').addEventListener('click', event => {
    if (event.target === document.getElementById('supplier-modal') || event.target.closest('[data-overlay-close]')) closeSupplierModal();
  });

  document.getElementById('save-personal-supplier').addEventListener('click', () => {
    const name = document.getElementById('supplier-name').value.trim();
    const endpoint = document.getElementById('supplier-endpoint').value.trim();
    if (!name || !endpoint) {
      showToast('请输入供应商名称和 Endpoint');
      return;
    }
    const values = {
      name,
      protocol: document.getElementById('supplier-protocol').value,
      endpoint,
      auth: document.getElementById('supplier-auth').value,
      models: document.getElementById('supplier-models').value.split(/[,，]/).map(model => model.trim()).filter(Boolean),
      status: document.getElementById('supplier-status').value
    };
    const existing = personalSuppliers.find(supplier => supplier.id === editingSupplierId);
    if (existing) {
      Object.assign(existing, values);
      showToast('已更新个人供应商：' + name);
    } else {
      personalSuppliers.push({ id: 'supplier-' + Date.now(), company: false, ...values });
      showToast('已添加个人供应商：' + name);
    }
    renderEmployeeSuppliers();
    closeSupplierModal();
  });

  document.getElementById('employee-supplier-list').addEventListener('click', event => {
    const button = event.target.closest('[data-supplier-action]');
    if (!button) return;
    const supplier = personalSuppliers.find(item => item.id === button.dataset.supplierId);
    if (!supplier || supplier.company) return;
    if (button.dataset.supplierAction === 'edit') {
      openSupplierModal(supplier);
    } else if (button.dataset.supplierAction === 'toggle') {
      supplier.status = supplier.status === '启用' ? '停用' : '启用';
      renderEmployeeSuppliers();
      showToast(supplier.name + ' 已' + (supplier.status === '启用' ? '启用' : '停用'));
    } else if (button.dataset.supplierAction === 'test') {
      showToast(supplier.name + ' 连接测试通过');
    } else if (button.dataset.supplierAction === 'delete') {
      const inUse = personalRoutes.some(route => route.primary.startsWith(supplier.name + ' ·') || route.backup.startsWith(supplier.name + ' ·'));
      if (inUse) {
        showToast('该供应商正在被个人路由使用，请先修改或删除相关路由');
        return;
      }
      personalSuppliers = personalSuppliers.filter(item => item.id !== supplier.id);
      renderEmployeeSuppliers();
      showToast('已删除个人供应商：' + supplier.name);
    }
  });

  document.getElementById('save-personal-model').addEventListener('click', () => {
    const name = document.getElementById('personal-model-name').value.trim();
    if (!name) {
      showToast('请输入个人模型名称');
      return;
    }
    const values = {
      name,
      strategy: document.getElementById('personal-strategy').value,
      primary: document.getElementById('personal-supplier').value,
      backup: document.getElementById('personal-backup').value,
      status: document.getElementById('personal-status').value
    };
    const existing = personalRoutes.find(route => route.id === editingRouteId);
    let savedRoute;
    if (existing) {
      Object.assign(existing, values);
      existing.backup = values.backup === '无备用' ? '' : values.backup;
      savedRoute = existing;
      showToast('已更新个人路由：' + name);
    } else {
      savedRoute = { id: 'route-' + Date.now(), slug: 'personal-' + Date.now().toString().slice(-6), ...values, backup: values.backup === '无备用' ? '' : values.backup };
      personalRoutes.push(savedRoute);
      showToast('已创建个人路由：' + name);
    }
    selectedRouteId = savedRoute.id;
    renderPersonalRoutes();
    closePersonalModel();
  });

  personalModelModal.addEventListener('click', event => {
    if (event.target === personalModelModal || event.target.closest('[data-overlay-close]')) closePersonalModel();
  });

  document.addEventListener('keydown', event => {
    if (event.key === 'Escape' && personalModelModal.classList.contains('open')) closePersonalModel();
  });

  function filterCompanyModels() {
    const query = document.getElementById('model-search').value.trim().toLowerCase();
    const filter = document.querySelector('[data-model-filter].active')?.dataset.modelFilter || 'all';
    let visible = 0;
    document.querySelectorAll('.model-card').forEach(card => {
      const matchesCategory = filter === 'all' || card.dataset.modelCategory === filter;
      const matchesQuery = !query || card.textContent.toLowerCase().includes(query);
      const show = matchesCategory && matchesQuery;
      card.hidden = !show;
      if (show) visible += 1;
    });
    document.getElementById('model-empty').hidden = visible > 0;
  }

  document.getElementById('model-search').addEventListener('input', filterCompanyModels);
  document.querySelectorAll('[data-model-filter]').forEach(button => {
    button.addEventListener('click', () => {
      button.parentElement.querySelectorAll('button').forEach(item => item.classList.toggle('active', item === button));
      filterCompanyModels();
    });
  });

  document.querySelectorAll('[data-use-model]').forEach(button => {
    button.addEventListener('click', () => {
      document.querySelectorAll('.model-card').forEach(card => card.classList.remove('selected'));
      button.closest('.model-card').classList.add('selected');
      showToast('已选择模型：' + button.dataset.useModel);
    });
  });

  renderPersonalRoutes();
  renderEmployeeSuppliers();

  document.querySelectorAll('[data-usage-filter]').forEach(button => {
    button.addEventListener('click', () => {
      button.parentElement.querySelectorAll('button').forEach(item => item.classList.toggle('active', item === button));
      const filter = button.dataset.usageFilter;
      document.querySelectorAll('#view-usage tbody tr[data-call-status]').forEach(row => {
        row.classList.toggle('hidden', filter !== 'all' && row.dataset.callStatus !== filter);
      });
    });
  });

  document.querySelectorAll('[data-copy]').forEach(button => {
    button.addEventListener('click', async () => {
      const text = button.dataset.copy;
      try {
        await navigator.clipboard.writeText(text);
        showToast('已复制：' + text);
      } catch {
        showToast('请手动复制：' + text);
      }
    });
  });

  document.querySelectorAll('[data-model]').forEach(button => {
    button.addEventListener('click', () => {
      switchView('models');
      const target = Array.from(document.querySelectorAll('[data-use-model]')).find(item => item.dataset.useModel === button.dataset.model);
      if (target) target.click();
    });
  });

  document.querySelectorAll('[data-test-model]').forEach(button => {
    button.addEventListener('click', () => {
      const original = button.textContent;
      button.disabled = true;
      button.textContent = '调用中…';
      setTimeout(() => {
        button.disabled = false;
        button.textContent = original;
        showToast(button.dataset.testModel + ' 测试调用成功');
      }, 700);
    });
  });

  document.querySelectorAll('[data-logout-device]').forEach(button => {
    button.addEventListener('click', () => {
      const row = button.closest('tr');
      const status = row.querySelector('.pill');
      status.className = 'pill gray';
      status.textContent = '已退出';
      button.remove();
      showToast('已退出设备：' + button.dataset.logoutDevice);
    });
  });
})();
