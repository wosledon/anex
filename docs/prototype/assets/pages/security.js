(function () {
  'use strict';

  window.ANEX_PAGES = window.ANEX_PAGES || {};

  window.ANEX_PAGES.security = {
    id: 'security',
    title: '安全与合规',
    html: `
        <section class="page" id="page-security">
          <div class="page-head"><div><h1>安全与合规</h1><p>统一管理数据出口、内容安全、凭证安全、审批和审计。</p></div><div class="page-actions"><button class="btn" data-toast="合规报告已生成"><svg class="icon sm"><use href="#i-download"/></svg>合规报告</button><button class="btn primary" data-toast="安全策略编辑表单已打开"><svg class="icon sm"><use href="#i-plus"/></svg>新建策略</button></div></div>
          <div class="security-grid">
            <div class="card security-card"><div class="icon-box"><svg class="icon"><use href="#i-shield"/></svg></div><h3>数据出口控制</h3><p>敏感数据仅允许指定供应商</p><div class="score">100%</div></div>
            <div class="card security-card amber"><div class="icon-box"><svg class="icon"><use href="#i-alert"/></svg></div><h3>待处理安全事件</h3><p>2 个中风险事件需要复核</p><div class="score">2</div></div>
            <div class="card security-card blue"><div class="icon-box"><svg class="icon"><use href="#i-lock"/></svg></div><h3>凭证轮转</h3><p>短期凭证自动续期正常</p><div class="score">99.98%</div></div>
            <div class="card security-card"><div class="icon-box"><svg class="icon"><use href="#i-check"/></svg></div><h3>审批事件完整性</h3><p>来源签名与内容哈希校验</p><div class="score">100%</div></div>
          </div>
          <div class="grid-equal">
            <div class="card"><div class="card-head"><div><h2>最近安全事件</h2><p>仅安全事件触发时保留必要上下文</p></div><button class="link-btn" data-toast="安全事件列表已打开">全部事件</button></div><div class="card-body flush"><table><thead><tr><th>事件</th><th>员工 / 组织</th><th>风险</th><th>处置</th><th>时间</th></tr></thead><tbody>
              <tr><td><strong>敏感信息识别</strong><div class="muted">身份证号 · 已脱敏</div></td><td>陈曦 / 交易平台组</td><td><span class="pill amber">中风险</span></td><td><span class="pill green">已阻断</span></td><td class="muted">15 分钟前</td></tr>
              <tr><td><strong>提示词注入</strong><div class="muted">检测到指令劫持尝试</div></td><td>未知外部请求</td><td><span class="pill red">高风险</span></td><td><span class="pill green">已阻断</span></td><td class="muted">42 分钟前</td></tr>
              <tr><td><strong>MCP 参数异常</strong><div class="muted">knowledge-server 参数超限</div></td><td>周岚 / 智能客服组</td><td><span class="pill amber">中风险</span></td><td><span class="pill blue">待复核</span></td><td class="muted">1 小时前</td></tr>
            </tbody></table></div></div>
            <div class="card"><div class="card-head"><div><h2>内容保留策略</h2><p>默认元数据优先</p></div><svg class="icon" style="color:var(--accent)"><use href="#i-eye"/></svg></div><div class="card-body"><div class="summary-row"><span>原始模型提示词与响应</span><b>默认不保留</b></div><div class="summary-row"><span>已注册提示词 / SKILL</span><b>按资产策略保存</b></div><div class="summary-row"><span>单次调用记录</span><b>资产 ID、版本、哈希</b></div><div class="summary-row"><span>安全事件上下文</span><b>触发时保留</b></div><div class="summary-row"><span>默认保留期限</span><b>30 天</b></div><div class="notice">普通员工和组织管理员不能查看安全事件原始上下文，仅授权安全人员可访问。</div></div></div>
          </div>
        </section>
    `,
    init() {}
  };
})();
