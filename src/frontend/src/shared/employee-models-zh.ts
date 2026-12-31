// Copyright 2026 Anex contributors
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.
// Modified to localize employee model discovery and testing controls (2026-12-31).

export const employeeModelsZh: Record<string, string> = {
  Coding: '代码',
  'Tool calling': '工具调用',
  Vision: '视觉',
  'Ready to test': '可测试',
  'Protocol unavailable': '协议不可用',
  'Testing and new routes are paused during maintenance.': '维护期间暂停测试和新建路由。',
  'This model is not accepting requests.': '此模型当前不接受请求。',
  'Wait for the model to recover before testing or creating a route.': '请等待模型恢复后再测试或新建路由。',
  'Ask your administrator to check the model’s native protocol and code.': '请联系管理员检查模型的原生协议和编码。',
  'This model is active, but tests may be slower or fail.': '模型已启用，但测试可能较慢或失败。',
  '{protocol} model authorized by your company.': '公司已授权的{protocol}模型。',
  'Company-authorized model.': '公司已授权的模型。',
  '{ms} ms': '{ms} 毫秒',
  '{count} company model': '{count} 个公司模型',
  '{count} active personal route': '{count} 条活跃个人路由',
  '{count} available supplier': '{count} 家可用供应商',
  'Company models:': '公司模型：',
  'Route availability could not be checked.': '无法检查路由可用性，请重试。',
  'Checking personal routes and suppliers…': '正在检查个人路由和供应商…',
  'Clear search': '清空搜索',
  'All categories': '全部类别',
  'Loading authorized models…': '正在加载已授权的模型…',
  'Authorized models could not be loaded.': '无法加载已授权的模型。',
  'Showing {shown} of {total} models': '显示 {shown} 个模型，共 {total} 个',
  'Show all models': '显示全部模型',
  'No authorized models yet': '暂无已授权的模型',
  'Models granted to you by your organization will appear here.': '组织授权给你的模型将显示在这里。',
  'Text to embed:': '待向量化文本：',
  'Query:': '查询：',
  'Documents:': '文档：',
  'Anex gateway readiness check.': 'Anex 网关就绪检查。',
  'A short weather forecast.': '一则简短的天气预报。',
  'One non-streaming request, up to {count} output tokens. The result disappears when you close this dialog.':
    '仅发送一次非流式请求，最多输出 {count} 个 Token。关闭弹窗后不再显示结果。',
  'Only this fixed sample is sent. The result disappears when you close this dialog.': '仅发送此固定样例。关闭弹窗后不再显示结果。',
  'Waiting for the model. Keep this dialog open.': '正在等待模型响应，请保持弹窗打开。',
  '{count} dimensions · first values: {values}': '{count} 维向量 · 前几个值：{values}',
  'Top document: #{index} · relevance score {score}': '排名第一的文档：#{index} · 相关性得分 {score}',
  'The model returned limited output.': '模型返回的内容有限。',
  'Preview shortened. The output limit may have been reached.': '预览已缩短，输出可能已达到上限。',
  'Token usage:': 'Token 用量：',
  '{count} input': '输入 {count}',
  '{count} output': '输出 {count}',
  '{count} total': '总计 {count}',
  'View usage records': '查看使用记录',
  'The gateway rejected this test. Check the model’s native protocol or contact your administrator.':
    '网关拒绝了本次测试，请检查模型的原生协议或联系管理员。',
  'Your session expired. Sign in again before testing.': '会话已过期，请重新登录后再测试。',
  'Model access or a security policy blocked this test. Contact your administrator.': '模型权限或安全策略阻止了本次测试，请联系管理员。',
  'This model is no longer available. Refresh the model center.': '此模型已不可用，请刷新模型中心。',
  'The model test timed out. Check usage records before retrying.': '模型测试超时，重试前请先查看使用记录。',
  'The request conflicts with current model or quota settings. Check your quota before retrying.': '请求与当前模型或配额设置冲突，重试前请检查配额。',
  'A rate or quota limit was reached. Check your quota and try again later.': '已触发限流或配额限制，请检查配额并稍后重试。',
  'The gateway returned an unexpected response. Check usage records before retrying.': '网关返回了异常响应，重试前请查看使用记录。',
  'The gateway could not complete this test. Try again later or share the trace ID with your administrator.':
    '网关未能完成测试，请稍后重试或将 Trace ID 提供给管理员。',
  'No test result was received. Check your connection and usage records before retrying.': '未收到测试结果，重试前请检查网络连接和使用记录。',
}
