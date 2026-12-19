(function () {
  'use strict';

  window.ANEX_PAGES = window.ANEX_PAGES || {};

  window.ANEX_PAGES.models = {
    id: 'models',
    title: '供应商与模型',
    html: `
        <section class="page" id="page-models">
          <div class="page-head"><div><h1>供应商与模型</h1><p>自定义供应商连接和模型配置在同一个流程中完成，models.dev 可作为初始化模板导入。</p></div><div class="page-actions"><button class="btn" id="sync-models"><svg class="icon sm"><use href="#i-refresh"/></svg>同步 models.dev</button><button class="btn primary" data-open-provider><svg class="icon sm"><use href="#i-plus"/></svg>添加供应商与模型</button></div></div>

          <div class="sync-panel"><div class="sync-icon"><svg class="icon lg"><use href="#i-refresh"/></svg></div><div><strong>models.dev 全量配置</strong><p>手动或每天自动同步供应商、模型、Endpoint、能力和价格等全部字段。</p></div><div class="right"><b>上次同步：今天 08:00</b>本次新增 2 个模型，更新 14 条价格</div></div>

          <div class="card">
            <div class="card-head"><div><h2>供应商与模型列表</h2><p>供应商与其下属模型一起展示，点击配置可统一维护连接和模型。</p></div><div class="right"><span class="pill gray">统一配置</span></div></div>
            <div class="card-body flush">
              <table id="models-table">
                <thead><tr><th>逻辑模型</th><th>实际模型 ID</th><th>接口协议</th><th>能力</th><th>上下文</th><th>输入 / 输出价格</th><th>今日调用</th><th>状态</th></tr></thead>
                <tbody>
                  <tr class="supplier-group"><td colspan="8"><div class="supplier-group-head"><div class="provider-logo">O</div><div><strong>OpenAI</strong><span class="sub">官方 API · 2 组凭据 · Vault 托管</span></div><span class="pill green">正常</span><div class="supplier-group-meta"><span>请求 <b>59.1k</b></span><span>延迟 <b>1.2s</b></span><span>错误率 <b>0.12%</b></span><button class="btn sm" data-open-provider>配置</button></div></div></td></tr>
                  <tr class="model-row"><td><div class="cell-main"><div class="mini-avatar">O</div><div><strong>gpt-5.2</strong><span>stable</span></div></div></td><td class="mono">gpt-5.2</td><td>OpenAI Responses</td><td><span class="pill blue">多模态</span> <span class="pill gray">工具</span></td><td class="mono">400K</td><td class="mono">$2.50 / $10.00</td><td>42,180</td><td><button class="switch on" aria-label="启用 gpt-5.2"></button></td></tr>
                  <tr class="model-row"><td><div class="cell-main"><div class="mini-avatar">O</div><div><strong>gpt-5-mini</strong><span>fast</span></div></div></td><td class="mono">gpt-5-mini</td><td>OpenAI Chat Completions</td><td><span class="pill gray">文本</span> <span class="pill gray">工具</span></td><td class="mono">128K</td><td class="mono">$0.25 / $1.00</td><td>31,540</td><td><button class="switch on" aria-label="启用 gpt-5-mini"></button></td></tr>

                  <tr class="supplier-group"><td colspan="8"><div class="supplier-group-head"><div class="provider-logo anthropic">A</div><div><strong>Anthropic</strong><span class="sub">官方 API · 1 组凭据 · Vault 托管</span></div><span class="pill green">正常</span><div class="supplier-group-meta"><span>请求 <b>33.4k</b></span><span>延迟 <b>1.6s</b></span><span>错误率 <b>0.08%</b></span><button class="btn sm" data-open-provider>配置</button></div></div></td></tr>
                  <tr class="model-row"><td><div class="cell-main"><div class="mini-avatar" style="background:#fce8df;color:#b45309">A</div><div><strong>claude-sonnet-5</strong><span>stable</span></div></div></td><td class="mono">claude-sonnet-5</td><td>Anthropic Messages</td><td><span class="pill blue">多模态</span> <span class="pill gray">工具</span></td><td class="mono">200K</td><td class="mono">$3.00 / $15.00</td><td>28,940</td><td><button class="switch on" aria-label="启用 claude-sonnet-5"></button></td></tr>

                  <tr class="supplier-group"><td colspan="8"><div class="supplier-group-head"><div class="provider-logo custom">P</div><div><strong>企业私有模型</strong><span class="sub">OpenAI 兼容 · 内网推理集群 · 3 个健康节点</span></div><span class="pill green">正常</span><div class="supplier-group-meta"><span>请求 <b>21.8k</b></span><span>延迟 <b>0.8s</b></span><span>错误率 <b>0.03%</b></span><button class="btn sm" data-open-provider>配置</button></div></div></td></tr>
                  <tr class="model-row"><td><div class="cell-main"><div class="mini-avatar" style="background:#e6f5f2;color:#0f766e">P</div><div><strong>qwen3-coder</strong><span>private</span></div></div></td><td class="mono">qwen3-coder-32b</td><td>OpenAI Chat Completions</td><td><span class="pill gray">代码</span> <span class="pill gray">工具</span></td><td class="mono">128K</td><td class="mono">¥1.20 / ¥3.60</td><td>18,220</td><td><button class="switch on" aria-label="启用 qwen3-coder"></button></td></tr>
                  <tr class="model-row"><td><div class="cell-main"><div class="mini-avatar" style="background:#f0eafa;color:#7c3aed">E</div><div><strong>text-embedding-4</strong><span>stable</span></div></div></td><td class="mono">bge-m3</td><td>OpenAI Embeddings</td><td><span class="pill blue">Embedding</span></td><td class="mono">32K</td><td class="mono">¥0.10 / —</td><td>7,550</td><td><button class="switch on" aria-label="启用 text-embedding-4"></button></td></tr>
                </tbody>
              </table>
            </div>
          </div>

          <div class="modal-backdrop" id="provider-modal" role="dialog" aria-modal="true" aria-labelledby="provider-modal-title">
            <div class="modal wide">
              <div class="modal-head"><svg class="icon" style="color:var(--accent)"><use href="#i-cube"/></svg><h2 id="provider-modal-title">添加供应商与模型</h2><button class="icon-btn" id="close-provider-modal" data-overlay-close aria-label="关闭"><svg class="icon"><use href="#i-close"/></svg></button></div>
              <div class="modal-tabs"><button class="active" data-provider-tab="custom">自定义供应商</button><button data-provider-tab="modelsdev">从 models.dev 导入</button></div>
              <div class="modal-body">
                <div data-provider-panel="custom">
                  <div class="form-grid">
                    <div class="field"><label>供应商名称</label><input placeholder="例如：企业私有模型" /></div>
                    <div class="field"><label>供应商接口协议</label><select><option>OpenAI 兼容</option><option>Anthropic Messages</option></select></div>
                    <div class="field full"><label>Endpoint</label><input placeholder="https://model.corp.example/v1" /></div>
                    <div class="field"><label>认证方式</label><select><option>Bearer Token</option><option>API Key</option><option>mTLS</option></select></div>
                    <div class="field"><label>凭据引用</label><input placeholder="vault://private-model/prod" /></div>
                  </div>
                </div>
                <div data-provider-panel="modelsdev" class="hidden">
                  <label class="provider-search"><svg class="icon sm"><use href="#i-search"/></svg><input placeholder="搜索 models.dev 供应商" /></label>
                  <div class="provider-option"><div class="provider-logo">O</div><div><strong>OpenAI</strong><span>官方供应商 · 模型、Endpoint、能力和价格</span></div><button class="btn sm" style="margin-left:auto">导入</button></div>
                  <div class="provider-option"><div class="provider-logo anthropic">A</div><div><strong>Anthropic</strong><span>官方供应商 · 模型、Endpoint、能力和价格</span></div><button class="btn sm" style="margin-left:auto">导入</button></div>
                  <div class="provider-option"><div class="provider-logo custom">D</div><div><strong>DeepSeek</strong><span>OpenAI 兼容供应商 · 将作为自定义供应商导入</span></div><button class="btn sm" style="margin-left:auto">导入</button></div>
                  <div class="notice">选择供应商后自动带出连接和模型配置；所有字段都可以在保存前覆盖。</div>
                </div>

                <div class="notice" style="margin:18px 0 12px;color:var(--ink);font-weight:620">模型配置</div>
                <div class="form-grid">
                  <div class="field"><label>逻辑模型名</label><input value="company-default" placeholder="调用方使用的模型名" /></div>
                  <div class="field"><label>实际模型 ID</label><input value="gpt-5.2" placeholder="供应商侧模型 ID" /></div>
                  <div class="field"><label>模型接口协议</label><select><option>OpenAI Chat Completions</option><option>OpenAI Responses</option><option>Anthropic Messages</option></select></div>
                  <div class="field"><label>模型能力</label><input value="多模态, 工具调用, 结构化输出" /></div>
                  <div class="field"><label>上下文长度</label><input value="400K" /></div>
                  <div class="field"><label>输入价格</label><input value="$2.50 / M" /></div>
                  <div class="field"><label>输出价格</label><input value="$10.00 / M" /></div>
                  <div class="field"><label>模型状态</label><select><option>启用</option><option>停用</option></select></div>
                </div>
              </div>
              <div class="modal-foot"><button class="btn" id="test-provider">测试连接</button><button class="btn" id="cancel-provider">取消</button><button class="btn primary" id="save-provider">保存供应商与模型</button></div>
            </div>
          </div>
        </section>
    `,
    init(ctx) {
      const { toast } = ctx;
      const root = document.getElementById('page-models');
      const providerModal = root.querySelector('#provider-modal');
      const providerModalTitle = root.querySelector('#provider-modal-title');

      function openProviderModal(isEdit) {
        providerModalTitle.textContent = isEdit ? '配置供应商与模型' : '添加供应商与模型';
        providerModal.classList.add('open');
      }

      function closeProviderModal() {
        providerModal.classList.remove('open');
      }

      root.addEventListener('click', event => {
        const openButton = event.target.closest('[data-open-provider]');
        if (openButton) {
          openProviderModal(openButton.textContent.trim() === '配置');
          return;
        }

        const tab = event.target.closest('[data-provider-tab]');
        if (tab) {
          tab.parentElement.querySelectorAll('button').forEach(button => {
            button.classList.toggle('active', button === tab);
          });
          root.querySelectorAll('[data-provider-panel]').forEach(panel => {
            panel.classList.toggle('hidden', panel.dataset.providerPanel !== tab.dataset.providerTab);
          });
          return;
        }

        const choice = event.target.closest('.choice');
        if (choice) {
          choice.parentElement.querySelectorAll('.choice').forEach(button => {
            button.classList.toggle('active', button === choice);
          });
          return;
        }

        if (event.target.closest('.provider-option .btn')) {
          toast('已从 models.dev 带出供应商与模型配置，可在下方覆盖后保存');
          return;
        }

        if (event.target.closest('#test-provider')) {
          toast('供应商连接测试通过，模型协议校验正常');
          return;
        }

        if (event.target.closest('#save-provider')) {
          closeProviderModal();
          toast('供应商与模型配置已保存');
          return;
        }

        if (event.target.closest('#close-provider-modal') || event.target.closest('#cancel-provider')) {
          closeProviderModal();
          return;
        }

        const modelSwitch = event.target.closest('.switch');
        if (modelSwitch) {
          modelSwitch.classList.toggle('on');
          const modelName = modelSwitch.getAttribute('aria-label').replace(/^(启用|停用)/, '');
          toast((modelSwitch.classList.contains('on') ? '已启用模型：' : '已停用模型：') + modelName);
          return;
        }

        const syncButton = event.target.closest('#sync-models');
        if (syncButton && !syncButton.disabled) {
          const original = syncButton.innerHTML;
          syncButton.innerHTML = '<svg class="icon sm"><use href="#i-refresh"/></svg>正在同步…';
          syncButton.disabled = true;
          setTimeout(() => {
            syncButton.innerHTML = original;
            syncButton.disabled = false;
            toast('models.dev 同步完成：新增 2 个模型，更新 14 条价格');
          }, 900);
        }
      });

      providerModal.addEventListener('click', event => {
        if (event.target === providerModal) closeProviderModal();
      });
    }
  };
})();
