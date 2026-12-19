(function () {
  'use strict';

  const registry = window.ANEX_PAGES = window.ANEX_PAGES || {};
  const pageRoot = document.getElementById('page-root');
  const toastStack = document.getElementById('toast-stack');
  const searchInput = document.getElementById('global-search');
  const mountedPages = new Map();
  const initializedPages = new Set();
  let currentPageId = '';
  let searchHiddenRows = new Set();

  function toast(message) {
    const node = document.createElement('div');
    node.className = 'toast';
    node.innerHTML = '<svg class="icon"><use href="#i-check"/></svg><span></span>';
    node.querySelector('span').textContent = message;
    toastStack.appendChild(node);
    setTimeout(() => node.remove(), 3200);
  }

  function escapeHtml(value) {
    return String(value).replace(/[&<>"']/g, ch => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#039;' }[ch]));
  }

  function restoreSearchRows() {
    searchHiddenRows.forEach(row => row.classList.remove('hidden'));
    searchHiddenRows.clear();
  }

  function closePageOverlays(pageElement) {
    if (!pageElement) return;
    pageElement.querySelectorAll('.modal-backdrop.open, .dag-drawer.open').forEach(overlay => {
      overlay.classList.remove('open');
    });
  }

  function getPage(id) {
    const page = registry[id];
    if (!page) throw new Error('未知页面：' + id);
    return page;
  }

  function loadPage(id) {
    if (mountedPages.has(id)) return mountedPages.get(id);

    const page = getPage(id);
    const template = document.createElement('template');
    template.innerHTML = page.html.trim();
    const section = template.content.firstElementChild;

    if (!section || section.tagName !== 'SECTION' || section.id !== 'page-' + id || !section.classList.contains('page')) {
      throw new Error('页面模板结构无效：' + id);
    }

    pageRoot.appendChild(section);
    mountedPages.set(id, section);
    return section;
  }

  function registerPage(page) {
    if (!page || typeof page.id !== 'string' || !page.id || typeof page.title !== 'string' || typeof page.html !== 'string') {
      throw new Error('页面模块必须包含 id、title 和 html');
    }
    if (Object.prototype.hasOwnProperty.call(registry, page.id)) {
      throw new Error('页面模块重复注册：' + page.id);
    }
    registry[page.id] = page;
    return page;
  }

  const ctx = Object.freeze({ toast, escapeHtml, showPage });

  function showPage(id, options = {}) {
    const page = registry[id];
    if (!page) return false;

    restoreSearchRows();

    if (currentPageId === id) {
      if (options.updateHash !== false && location.hash !== '#' + id) {
        history.pushState(null, '', '#' + id);
      }
      return true;
    }

    if (currentPageId) closePageOverlays(mountedPages.get(currentPageId));

    const pageElement = loadPage(id);
    pageRoot.querySelectorAll('.page.active').forEach(activePage => activePage.classList.remove('active'));
    pageElement.classList.add('active');

    document.querySelectorAll('.nav-item[data-page]').forEach(navItem => {
      navItem.classList.toggle('active', navItem.dataset.page === id);
    });
    document.getElementById('breadcrumb-current').textContent = page.title;
    currentPageId = id;

    if (!initializedPages.has(id)) {
      initializedPages.add(id);
      try {
        if (typeof page.init === 'function') page.init(ctx);
      } catch (error) {
        console.error('[Anex] 页面初始化失败：' + id, error);
        toast('页面初始化失败，请查看控制台');
      }
    }

    if (options.scroll !== false) window.scrollTo({ top: 0, behavior: 'smooth' });
    if (options.updateHash !== false && location.hash !== '#' + id) {
      history.pushState(null, '', '#' + id);
    }
    return true;
  }

  function routeFromLocation() {
    let id = 'overview';
    try {
      id = decodeURIComponent(location.hash.slice(1)) || 'overview';
    } catch (_) {
      id = 'overview';
    }

    if (!registry[id]) id = 'overview';
    if (!registry[id]) {
      console.error('[Anex] 没有可用的页面模块');
      return;
    }

    showPage(id, { updateHash: false });
    if (location.hash !== '#' + id) history.replaceState(null, '', '#' + id);
  }

  function runGlobalSearch() {
    restoreSearchRows();
    const query = searchInput.value.trim().toLowerCase();
    if (!query || !currentPageId) return;

    const page = mountedPages.get(currentPageId);
    let found = 0;
    page.querySelectorAll('tbody tr').forEach(row => {
      const matches = row.textContent.toLowerCase().includes(query);
      row.classList.toggle('hidden', !matches);
      if (matches) {
        found += 1;
      } else {
        searchHiddenRows.add(row);
      }
    });
    toast(found ? `找到 ${found} 条匹配记录` : '当前页面没有匹配记录');
  }

  function getTopmostOverlay() {
    const overlays = Array.from(document.querySelectorAll('.modal-backdrop.open, .dag-drawer.open'));
    return overlays.reduce((topmost, overlay) => {
      if (!topmost) return overlay;
      const overlayZ = Number(getComputedStyle(overlay).zIndex) || 0;
      const topmostZ = Number(getComputedStyle(topmost).zIndex) || 0;
      return overlayZ >= topmostZ ? overlay : topmost;
    }, null);
  }

  function bindGlobalEvents() {
    document.addEventListener('click', event => {
      const target = event.target instanceof Element ? event.target : null;
      if (!target) return;

      const toastTrigger = target.closest('[data-toast]');
      if (toastTrigger) toast(toastTrigger.dataset.toast);

      const pageLink = target.closest('[data-page-link]');
      if (pageLink) showPage(pageLink.dataset.pageLink);

      const navItem = target.closest('.nav-item[data-page]');
      if (navItem) showPage(navItem.dataset.page);

      const segmentButton = target.closest('.segmented button');
      if (segmentButton && !segmentButton.closest('[data-range]')) {
        segmentButton.parentElement.querySelectorAll('button').forEach(button => {
          button.classList.toggle('active', button === segmentButton);
        });
      }
    });

    searchInput.addEventListener('keydown', event => {
      if (event.key === 'Enter') {
        event.preventDefault();
        runGlobalSearch();
      }
    });
    searchInput.addEventListener('search', () => {
      if (!searchInput.value.trim()) restoreSearchRows();
    });

    document.addEventListener('keydown', event => {
      if ((event.metaKey || event.ctrlKey) && event.key.toLowerCase() === 'k') {
        event.preventDefault();
        searchInput.focus();
        searchInput.select();
        return;
      }

      if (event.key !== 'Escape') return;
      const overlay = getTopmostOverlay();
      if (!overlay) return;

      const closeTrigger = overlay.querySelector('[data-overlay-close]');
      if (closeTrigger) {
        closeTrigger.click();
      } else {
        overlay.classList.remove('open');
      }
      event.preventDefault();
    });

    window.addEventListener('hashchange', routeFromLocation);
    window.addEventListener('popstate', routeFromLocation);
  }

  function boot() {
    const pages = Object.entries(registry);
    if (!pages.length) {
      console.error('[Anex] 没有注册页面模块');
      return;
    }

    pages.forEach(([id, page]) => {
      if (page.id !== id) console.error('[Anex] 页面注册 ID 不一致：' + id);
    });

    bindGlobalEvents();
    routeFromLocation();
  }

  window.ANEX_APP = Object.freeze({ registerPage, loadPage, showPage, toast, escapeHtml });

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', boot, { once: true });
  } else {
    boot();
  }
})();
