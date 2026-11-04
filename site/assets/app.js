/* PCL Tools 官网脚本：主题、滚动进度、进场观察、数字滚动、复制校验值 */
(function () {
  'use strict';

  var root = document.documentElement;
  var STORE = 'pcltools-theme';

  /* ---------- 深浅色 ---------- */
  var saved = null;
  try { saved = localStorage.getItem(STORE); } catch (e) { saved = null; }

  // 地址栏带 ?theme=light / dark / auto 时优先使用（方便分享指定配色）
  var forced = null;
  try {
    var q = new URLSearchParams(location.search).get('theme');
    if (q === 'light' || q === 'dark' || q === 'auto') forced = q;
  } catch (e) { forced = null; }

  if (forced) root.dataset.theme = forced;
  else if (saved === 'light' || saved === 'dark') root.dataset.theme = saved;
  else root.dataset.theme = 'auto';

  // ?static=1 跳过进场动画（截图、分享静态页面时用）
  if (/[?&]static=1\b/.test(location.search)) root.setAttribute('data-static', '');

  function systemDark() {
    return window.matchMedia && window.matchMedia('(prefers-color-scheme: dark)').matches;
  }
  function effectiveDark() {
    var t = root.dataset.theme;
    return t === 'dark' || (t === 'auto' && systemDark());
  }
  function syncThemeColor() {
    var meta = document.querySelector('meta[name="theme-color"]');
    if (meta) meta.setAttribute('content', effectiveDark() ? '#0b0d12' : '#f6f7fb');
  }
  syncThemeColor();

  var toggle = document.getElementById('themeToggle');
  if (toggle) {
    toggle.addEventListener('click', function () {
      var next = effectiveDark() ? 'light' : 'dark';
      root.dataset.theme = next;
      try { localStorage.setItem(STORE, next); } catch (e) { /* 忽略隐私模式 */ }
      syncThemeColor();
    });
  }
  if (window.matchMedia) {
    var mq = window.matchMedia('(prefers-color-scheme: dark)');
    var onScheme = function () { if (root.dataset.theme === 'auto') syncThemeColor(); };
    if (mq.addEventListener) mq.addEventListener('change', onScheme);
    else if (mq.addListener) mq.addListener(onScheme);
  }

  /* ---------- 滚动：顶部进度条 + 导航吸顶 ---------- */
  var fill = document.getElementById('scrollFill');
  var nav = document.getElementById('nav');
  var ticking = false;

  function onScroll() {
    if (ticking) return;
    ticking = true;
    window.requestAnimationFrame(function () {
      var doc = document.documentElement;
      var max = doc.scrollHeight - window.innerHeight;
      if (fill) fill.style.width = (max > 0 ? Math.min(100, (window.scrollY / max) * 100) : 0) + '%';
      if (nav) nav.classList.toggle('is-stuck', window.scrollY > 14);
      ticking = false;
    });
  }
  window.addEventListener('scroll', onScroll, { passive: true });
  window.addEventListener('resize', onScroll);
  onScroll();

  /* ---------- 进场观察 ---------- */
  var items = [].slice.call(document.querySelectorAll('.reveal'));
  if ('IntersectionObserver' in window) {
    var io = new IntersectionObserver(function (entries) {
      entries.forEach(function (en) {
        if (en.isIntersecting) {
          en.target.classList.add('is-in');
          io.unobserve(en.target);
        }
      });
    }, { threshold: 0.12, rootMargin: '0px 0px -8% 0px' });
    items.forEach(function (el) { io.observe(el); });
  } else {
    items.forEach(function (el) { el.classList.add('is-in'); });
  }

  /* ---------- 数字滚动 ---------- */
  var counters = [].slice.call(document.querySelectorAll('[data-count]'));
  function runCount(el) {
    var target = parseInt(el.getAttribute('data-count'), 10) || 0;
    if (root.hasAttribute('data-static')) { el.textContent = String(target); return; }
    var start = null;
    var dur = 700;
    function step(ts) {
      if (start === null) start = ts;
      var p = Math.min(1, (ts - start) / dur);
      var eased = 1 - Math.pow(1 - p, 3);
      el.textContent = String(Math.round(target * eased));
      if (p < 1) window.requestAnimationFrame(step);
    }
    window.requestAnimationFrame(step);
  }
  if ('IntersectionObserver' in window) {
    var io2 = new IntersectionObserver(function (entries) {
      entries.forEach(function (en) {
        if (en.isIntersecting) {
          runCount(en.target);
          io2.unobserve(en.target);
        }
      });
    }, { threshold: 0.5 });
    counters.forEach(function (el) { io2.observe(el); });
  } else {
    counters.forEach(function (el) { el.textContent = el.getAttribute('data-count'); });
  }

  /* ---------- 复制校验值 ---------- */
  var hash = document.getElementById('hash');
  var copyBtn = document.getElementById('copyHash');
  if (hash && copyBtn) {
    copyBtn.addEventListener('click', function () {
      var text = (hash.textContent || '').trim();
      var done = function () {
        var old = copyBtn.textContent;
        copyBtn.textContent = '已复制';
        copyBtn.disabled = true;
        window.setTimeout(function () {
          copyBtn.textContent = old;
          copyBtn.disabled = false;
        }, 1400);
      };
      if (navigator.clipboard && navigator.clipboard.writeText) {
        navigator.clipboard.writeText(text).then(done, fallback);
      } else {
        fallback();
      }
      function fallback() {
        var ta = document.createElement('textarea');
        ta.value = text;
        ta.style.position = 'fixed';
        ta.style.opacity = '0';
        document.body.appendChild(ta);
        ta.select();
        try { document.execCommand('copy'); done(); } catch (e) { /* 忽略 */ }
        document.body.removeChild(ta);
      }
    });
  }

  /* ---------- 卡片随鼠标轻微倾斜（只在桌面端） ---------- */
  if (window.matchMedia && window.matchMedia('(hover: hover)').matches &&
      !window.matchMedia('(prefers-reduced-motion: reduce)').matches) {
    [].slice.call(document.querySelectorAll('.card')).forEach(function (card) {
      card.addEventListener('mousemove', function (ev) {
        var r = card.getBoundingClientRect();
        var dx = (ev.clientX - r.left) / r.width - 0.5;
        var dy = (ev.clientY - r.top) / r.height - 0.5;
        card.style.transform = 'translateY(-5px) rotateX(' + (-dy * 2.2).toFixed(2) + 'deg) rotateY(' + (dx * 2.2).toFixed(2) + 'deg)';
      });
      card.addEventListener('mouseleave', function () { card.style.transform = ''; });
    });
  }
})();
