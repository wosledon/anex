(function () {
  'use strict';

  window.ANEX_PAGES = window.ANEX_PAGES || {};

  window.ANEX_PAGES.settings = {
    id: 'settings',
    title: '系统设置',
    html: `
        <section class="page" id="page-settings">
          <div class="page-head"><div><h1>系统设置</h1><p>配置组织同步、环境、通知、保留策略和系统参数。</p></div><div class="page-actions"><button class="btn primary" data-toast="系统设置已保存"><svg class="icon sm"><use href="#i-check"/></svg>保存设置</button></div></div>
          <div class="grid-equal">
            <div class="card"><div class="card-head"><div><h2>组织架构 API 同步</h2><p>与企业 HR / 组织平台对接</p></div><span class="pill green">已连接</span></div><div class="card-body"><dl class="info-list"><dt>同步来源</dt><dd>企业 HR OpenAPI</dd><dt>同步频率</dt><dd>每天 08:00</dd><dt>同步范围</dt><dd>组织树、用户归属、负责人</dd><dt>鉴权方式</dt><dd>OAuth 2.0 + mTLS</dd><dt>失败重试</dt><dd>3 次，间隔 5 分钟</dd></dl></div></div>
            <div class="card"><div class="card-head"><div><h2>安全与保留</h2><p>内容记录和审计策略</p></div><svg class="icon" style="color:var(--accent)"><use href="#i-lock"/></svg></div><div class="card-body"><dl class="info-list"><dt>原始提示词与响应</dt><dd>默认不保留</dd><dt>安全事件上下文</dt><dd>触发时保留 30 天</dd><dt>审计日志</dt><dd>保留 365 天</dd><dt>访问令牌有效期</dt><dd>15 分钟</dd><dt>刷新凭证有效期</dt><dd>8 小时</dd></dl></div></div>
          </div>
        </section>
    `,
    init() {}
  };
})();
