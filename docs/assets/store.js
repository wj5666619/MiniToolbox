/* ==========================================================================
   10 / OPEN STORE — 页面逻辑
   数据：GitHub 开放检索 + Gitee 组织仓库 / 精确直查（均支持 CORS，纯前端直连）
   原则：不落库、不中转、不伪造数据；接口给什么就显示什么
   ========================================================================== */
(function () {
  'use strict';

  var GH = 'https://api.github.com';
  var GE = 'https://gitee.com/api/v5';
  var PER_GH = 24;          // GitHub 每页
  var PER_GE = 100;         // Gitee 每页
  var GE_MAX_PAGE = 3;      // Gitee 单组织最多翻 3 页，省匿名配额
  var TTL = 15 * 60 * 1000; // 缓存 15 分钟，省 Gitee 的匿名额度

  var ORGS = [
    { id: 'dromara', n: 'dromara', d: '国产 Java 组件集合' },
    { id: 'alibaba', n: 'alibaba', d: '阿里巴巴开源' },
    { id: 'apache', n: 'apache', d: 'Apache 项目镜像' },
    { id: 'baidu', n: 'baidu', d: '百度开源' },
    { id: 'Tencent', n: 'Tencent', d: '腾讯开源' },
    { id: 'halo-dev', n: 'halo-dev', d: 'Halo 建站生态' },
    { id: 'paddlepaddle', n: 'paddlepaddle', d: '飞桨深度学习' }
  ];

  var LANGS = ['all', 'C#', 'JavaScript', 'TypeScript', 'Python', 'Go', 'Java', 'Rust', 'C++', 'C', 'Swift'];

  var LANG_COLOR = {
    'C#': '#178600', 'JavaScript': '#f1e05a', 'TypeScript': '#3178c6', 'Python': '#3572A5',
    'Go': '#00ADD8', 'Java': '#b07219', 'Rust': '#dea584', 'C++': '#f34b7d',
    'C': '#555555', 'Swift': '#F05138', 'HTML': '#e34c26', 'CSS': '#563d7c',
    'Vue': '#41b883', 'Shell': '#89e051', 'PHP': '#4F5D95', 'Ruby': '#701516',
    'Kotlin': '#A97BFF', 'Dart': '#00B4AB', 'Lua': '#000080', 'Markdown': '#083fa1'
  };

  var S = {
    plat: 'gitee',
    org: 'all',
    lang: 'all',
    q: '',
    sort: 'mix',
    page: 1,
    show: 48,         // 一屏先渲染多少个，避免一次塞几百张卡
    view: 0,          // 当前筛选后总数
    items: [],
    total: 0,
    rate: null,
    busy: false,
    geCursor: {},     // org -> 已取页码
    sel: null,
    rendered: [],     // 当前渲染出来的列表（抽屉左右切换用）
    favOnly: false,   // 「我的收藏」筛选
    autoTried: false, // Gitee 首次失败是否已自动降级过，避免来回跳
    mirror: 'ghproxy' // 下载通道，记住用户上次选的
  };

  var FAV_KEY = 'st:fav:v1';

  /* ---------------- 收藏（存本机，不上传） ---------------- */

  function favMap() {
    try {
      var raw = localStorage.getItem(FAV_KEY);
      var o = raw ? JSON.parse(raw) : {};
      return (o && typeof o === 'object') ? o : {};
    } catch (e) { return {}; }
  }

  function favKey(it) { return it.plat + ':' + it.full.toLowerCase(); }

  function isFav(it) {
    var m = favMap();
    return !!m[favKey(it)];
  }

  function toggleFav(it) {
    var m = favMap();
    var k = favKey(it);
    if (m[k]) { delete m[k]; toast('已取消收藏 · ' + it.full); }
    else {
      m[k] = { plat: it.plat, full: it.full, name: it.name, ts: Date.now() };
      toast('已收藏 · ' + it.full);
    }
    try { localStorage.setItem(FAV_KEY, JSON.stringify(m)); } catch (e) { }
    return !!m[k];
  }

  function favCount() { return Object.keys(favMap()).length; }

  /* ---------------- 轻提示 ---------------- */

  var toastTimer = null;
  function toast(msg) {
    var t = $('stToast');
    if (!t) return;
    t.textContent = msg;
    t.classList.add('is-on');
    if (toastTimer) clearTimeout(toastTimer);
    toastTimer = setTimeout(function () { t.classList.remove('is-on'); }, 2600);
  }

  /* ---------------- 下载通道 ----------------
     站点是纯静态，文件本身必然还在上游的 CDN 上（我们不中转、不缓存、不掏磁盘）。
     能替用户省掉的是两件事：不让你先落到外站页面上再自己找按钮；
     以及 GitHub 直连拉不动时，一条命令换到能通的镜像继续下。 */

  var MIRROR_KEY = 'st:mirror:v2';

  var MIRRORS = [
    { id: 'ghproxy', n: 'gh-proxy.com', gh: 'https://gh-proxy.com/' },
    { id: 'ghfast', n: 'ghfast.top', gh: 'https://ghfast.top/' },
    { id: 'ghproxyorg', n: 'gh-proxy.org', gh: 'https://gh-proxy.org/' },
    { id: 'direct', n: '官方直连', gh: '' }
  ];

  function mirrorById(id) {
    for (var i = 0; i < MIRRORS.length; i++) if (MIRRORS[i].id === id) return MIRRORS[i];
    return MIRRORS[0];
  }

  function savedMirror() {
    try {
      var v = localStorage.getItem(MIRROR_KEY);
      if (v && mirrorById(v).id === v) return v;
    } catch (e) { }
    return 'ghproxy';
  }

  function withMirror(url, mid) {
    var m = mirrorById(mid);
    if (!m || !m.gh) return url;
    // 只给 GitHub 系地址套镜像；Gitee 的域名镜像不认，套了反而打不开
    if (url.indexOf('https://github.com/') !== 0) return url;
    return m.gh + url;
  }

  function applyMirrorAll(root) {
    if (!root) return;
    var as = root.querySelectorAll('a[data-raw]');
    for (var i = 0; i < as.length; i++) {
      as[i].href = withMirror(as[i].getAttribute('data-raw'), S.mirror);
    }
  }

  // 通道换了以后，卡片下沿那条下载提示也要跟着换字
  function updateCardDlLabels() {
    var mm = mirrorById(S.mirror);
    var nodes = document.querySelectorAll('#stGrid .st-card-dl');
    for (var i = 0; i < nodes.length; i++) {
      var p = nodes[i].getAttribute('data-plat');
      nodes[i].textContent = '↓ 源码 ZIP' + (p === 'github' && mm.gh ? ' · ' + mm.n : '');
    }
  }

  function fmtSize(b) {
    var n = Number(b || 0);
    if (!n) return '';
    if (n >= 1048576) return (n / 1048576).toFixed(1) + ' MB';
    if (n >= 1024) return Math.round(n / 1024) + ' KB';
    return n + ' B';
  }

  function $(id) { return document.getElementById(id); }

  function el(tag, cls, text) {
    var n = document.createElement(tag);
    if (cls) n.className = cls;
    if (text != null) n.textContent = text;
    return n;
  }

  function num(v) {
    var n = Number(v || 0);
    if (!isFinite(n)) n = 0;
    if (n >= 1000000) return (n / 1000000).toFixed(1).replace(/\.0$/, '') + 'M';
    if (n >= 1000) return (n / 1000).toFixed(1).replace(/\.0$/, '') + 'k';
    return String(n);
  }

  function ago(iso) {
    if (!iso) return '未知';
    var t = Date.parse(iso);
    if (!t) return '未知';
    var d = Math.max(0, Date.now() - t);
    var day = Math.floor(d / 86400000);
    if (day === 0) {
      var h = Math.floor(d / 3600000);
      if (h === 0) return '刚刚';
      return h + ' 小时前';
    }
    if (day < 30) return day + ' 天前';
    var mo = Math.floor(day / 30);
    if (mo < 12) return mo + ' 个月前';
    return Math.floor(mo / 12) + ' 年前';
  }

  function lic(it) {
    var l = (it && it.lic) || '';
    if (!l) return '';
    return l.length > 12 ? l.slice(0, 12) : l;
  }

  function b64utf8(b64) {
    try {
      var bin = atob(String(b64 || '').replace(/\s/g, ''));
      var bytes = new Uint8Array(bin.length);
      for (var i = 0; i < bin.length; i++) bytes[i] = bin.charCodeAt(i);
      if (window.TextDecoder) return new TextDecoder('utf-8').decode(bytes);
      return bin;
    } catch (e) { return ''; }
  }

  /* ---------------- 状态条 ---------------- */

  function status(state, text) {
    var box = $('stStatus');
    box.setAttribute('data-state', state);
    $('stStatusText').textContent = text;
  }

  function setPlatName() {
    $('stPlatName').textContent = S.plat === 'gitee' ? 'GITEE' : 'GITHUB';
  }

  function setView() {
    var v;
    if (S.plat === 'gitee') {
      v = S.org === 'all' ? '组织广场' : S.org;
    } else {
      v = S.lang === 'all' ? '全语言' : S.lang;
    }
    $('stView').textContent = v;
  }

  function setRate(v) {
    S.rate = v;
    $('stRate').textContent = (v == null || v === '') ? 'N/A' : String(v);
    var box = $('stRate');
    box.style.color = (v != null && v !== '' && Number(v) <= 3) ? 'var(--st-err)' : '';
  }

  function setCount(n) {
    $('stItems').textContent = num(n);
  }

  /* ---------------- 请求 ---------------- */

  function cacheGet(key) {
    try {
      var raw = sessionStorage.getItem('st2:' + key);
      if (!raw) return null;
      var o = JSON.parse(raw);
      if (!o || !o.t || Date.now() - o.t > TTL) return null;
      return o.v;
    } catch (e) { return null; }
  }

  function cacheSet(key, v) {
    try { sessionStorage.setItem('st2:' + key, JSON.stringify({ t: Date.now(), v: v })); } catch (e) { }
  }

  function api(url) {
    var ctrl = null, timer = null;
    var opt = { headers: { 'Accept': 'application/json' }, cache: 'no-store' };
    try {
      ctrl = new AbortController();
      opt.signal = ctrl.signal;
      timer = setTimeout(function () { try { ctrl.abort(); } catch (e) { } }, 16000);
    } catch (e) { }

    return fetch(url, opt).then(function (r) {
      if (timer) clearTimeout(timer);
      var left = r.headers.get('x-ratelimit-remaining');
      if (left !== null) setRate(left);
      if (!r.ok) {
        return r.text().then(function (t) {
          var msg = '';
          try { msg = (JSON.parse(t) || {}).message || ''; } catch (e) { msg = ''; }
          var err = new Error(msg || ('HTTP ' + r.status));
          err.status = r.status;
          throw err;
        });
      }
      return r.json();
    }).catch(function (e) {
      if (timer) clearTimeout(timer);
      throw e;
    });
  }

  /* ---------------- 归一化 ---------------- */

  function fromGitee(o) {
    return {
      plat: 'gitee',
      full: o.full_name || '',
      owner: (o.owner && o.owner.login) || (o.namespace && o.namespace.path) || '',
      name: o.name || (o.full_name || '').split('/').pop(),
      desc: (o.description || '').trim(),
      lang: o.language || '',
      stars: o.stargazers_count || 0,
      forks: o.forks_count || 0,
      issues: o.open_issues_count || 0,
      lic: (o.license && (o.license.spdx_id || o.license.name)) || '',
      branch: o.default_branch || 'master',
      updated: o.updated_at || o.pushed_at || '',
      html: o.html_url || ('https://gitee.com/' + (o.full_name || '')),
      avatar: (o.owner && o.owner.avatar_url) || '',
      gvp: !!o.gvp
    };
  }

  function fromGithub(o) {
    return {
      plat: 'github',
      full: o.full_name || '',
      owner: (o.owner && o.owner.login) || '',
      name: o.name || '',
      desc: (o.description || '').trim(),
      lang: o.language || '',
      stars: o.stargazers_count || 0,
      forks: o.forks_count || 0,
      issues: o.open_issues_count || 0,
      lic: (o.license && (o.license.spdx_id || o.license.name)) || '',
      branch: o.default_branch || 'main',
      updated: o.pushed_at || o.updated_at || '',
      html: o.html_url || ('https://github.com/' + (o.full_name || '')),
      avatar: (o.owner && o.owner.avatar_url) || '',
      gvp: false
    };
  }

  /* ---------------- 排序 / 过滤 ---------------- */

  function sortItems(list) {
    var arr = list.slice();
    if (S.sort === 'updated') {
      arr.sort(function (a, b) { return (Date.parse(b.updated) || 0) - (Date.parse(a.updated) || 0); });
    } else if (S.sort === 'name') {
      arr.sort(function (a, b) { return a.full.toLowerCase().localeCompare(b.full.toLowerCase()); });
    } else {
      arr.sort(function (a, b) { return b.stars - a.stars; });
      if (S.sort === 'mix') arr = diversify(arr);
    }
    return arr;
  }

  // 「推荐」排序：先让每个作者各出两个，再补剩下的。
  // dromara 这类组织里个人项目扎堆，纯按星标会在首屏刷出一屏同一个作者。
  function diversify(list) {
    var seen = {}, first = [], rest = [];
    list.forEach(function (it) {
      var k = (it.owner || '').toLowerCase();
      seen[k] = (seen[k] || 0) + 1;
      if (seen[k] <= 2) first.push(it);
      else rest.push(it);
    });
    return first.concat(rest);
  }

  function filterLocal(list) {
    var arr = list;
    if (S.favOnly) {
      var m = favMap();
      arr = arr.filter(function (it) { return !!m[favKey(it)]; });
    }
    var q = S.q.trim().toLowerCase();
    if (!q) return arr;
    var parts = q.split(/\s+/);
    return arr.filter(function (it) {
      var hay = (it.full + ' ' + it.desc + ' ' + it.lang).toLowerCase();
      for (var i = 0; i < parts.length; i++) {
        if (hay.indexOf(parts[i]) < 0) return false;
      }
      return true;
    });
  }

  function isRepoPath(q) {
    return /^[\w.\-]+\/[\w.\-]+$/.test((q || '').trim());
  }

  /* ---------------- Gitee ---------------- */

  // 还没取过的组织。Gitee 匿名只给 60 次/小时，所以一次不去拉七个，
  // 首次取两个，点「加载更多」再补两个，最多七次就收拾完。
  function pendingOrgs() {
    var out = [];
    if (S.org !== 'all') {
      if (!S.geCursor[S.org]) out.push(S.org);
      return out;
    }
    for (var i = 0; i < ORGS.length; i++) {
      if (!S.geCursor[ORGS[i].id]) out.push(ORGS[i].id);
    }
    return out;
  }

  function loadGitee(reset) {
    if (S.busy) return;

    if (reset) {
      S.busy = true;
      S.items = [];
      S.page = 1;
      S.show = 48;
      S.geCursor = {};
      renderSkeleton(8);
      status('busy', 'LOADING / GITEE');
    }

    var pending = pendingOrgs();
    if (!pending.length) {
      S.busy = false;
      renderList();
      status('idle', 'READY / ' + S.items.length + ' REPOS');
      return;
    }

    var batch = pending.slice(0, 2);
    var jobs = batch.map(function (org) {
      S.geCursor[org] = 1;
      var key = 'ge:' + org + ':1';
      var c = cacheGet(key);
      if (c) return Promise.resolve({ org: org, data: c });
      var url = GE + '/orgs/' + encodeURIComponent(org) + '/repos?per_page=' + PER_GE + '&page=1';
      return api(url).then(function (d) {
        cacheSet(key, d);
        return { org: org, data: d };
      }).catch(function (e) {
        return { org: org, err: e };
      });
    });

    Promise.all(jobs).then(function (res) {
      var errs = [];
      res.forEach(function (r) {
        if (r.err) {
          errs.push(r.org);
          S.geCursor[r.org] = 0;   // 失败了就回滚，下次还能重试
          return;
        }
        var arr = Array.isArray(r.data) ? r.data : (r.data && r.data.repos) || [];
        arr.forEach(function (o) {
          if (!o || !o.full_name) return;
          if (o.private || o.internal) return;
          S.items.push(fromGitee(o));
        });
      });
      dedupe();
      S.busy = false;
      renderList();

      var got = 0;
      ORGS.forEach(function (o) { if (S.geCursor[o.id]) got++; });

      if (errs.length && !S.items.length) {
        // 首屏就撞额度上限，别让用户对着一片空白：自动切到 GitHub，并说明原因
        if (!S.autoTried && S.plat === 'gitee' && !isRepoPath(S.q)) {
          S.autoTried = true;
          status('warn', 'FALLBACK / 转 GitHub');
          toast('Gitee 匿名额度这会儿用完了，先给你切到 GitHub 逛；额度恢复后可以点回 GITEE');
          switchToGithub();
          return;
        }
        status('err', 'QUOTA / 接口拒绝');
        renderError('Gitee 组织接口这次没给数据。',
          '匿名访问的额度是 60 次/小时，用完了要等一会儿；也可以先切到 GitHub 检索，那边是另一套额度。',
          '改逛 GitHub', switchToGithub);
      } else if (errs.length) {
        status('warn', 'PARTIAL / 已取 ' + got + ' 组织');
      } else {
        status('idle', 'READY / ' + S.items.length + ' REPOS');
      }
      refreshMore();
    });
  }

  function dedupe() {
    var seen = {}, out = [];
    S.items.forEach(function (it) {
      var k = it.plat + ':' + it.full.toLowerCase();
      if (seen[k]) return;
      seen[k] = 1;
      out.push(it);
    });
    S.items = out;
  }

  /* ---------------- GitHub ---------------- */

  function ghQuery() {
    var q = S.q.trim();
    var bits = [];
    if (q && !isRepoPath(q)) bits.push(q);
    if (S.lang !== 'all') bits.push('language:"' + S.lang + '"');
    bits.push('stars:>100');
    return bits.join(' ');
  }

  function loadGithub(reset, repoMode) {
    if (S.busy) return;

    if (repoMode) {
      S.busy = true;
      renderSkeleton(3);
      status('busy', 'LOOKUP / ' + repoMode);
      var key0 = 'gh:repo:' + repoMode.toLowerCase();
      var c0 = cacheGet(key0);
      (c0 ? Promise.resolve(c0) : api(GH + '/repos/' + repoMode).then(function (d) { cacheSet(key0, d); return d; }))
        .then(function (d) {
          S.busy = false;
          S.items = [fromGithub(d)];
          S.total = 1;
          S.page = 1;
          renderList();
          status('idle', 'READY / 1 REPO');
          refreshMore();
        }).catch(function (e) {
          S.busy = false;
          renderList();
          if (e.status === 404) {
            status('warn', 'NOT FOUND');
            renderError('GitHub 上找不到这个仓库：' + repoMode, '检查 owner/repo 的写法，或者它可能已经改名、转私有、被删除。');
          } else {
            status('err', 'FAIL');
            renderError('查询失败：' + e.message, e.status === 403 ? '匿名配额用完了（10 次/分钟），等一分钟再试。' : '');
          }
          refreshMore();
        });
      return;
    }

    if (reset) {
      S.busy = true;
      S.items = [];
      S.page = 1;
      S.show = 48;
      renderSkeleton(8);
      status('busy', 'LOADING / GITHUB');
    }

    var q = ghQuery();
    var sort = S.sort === 'updated' ? 'updated' : 'stars';
    var url = GH + '/search/repositories?q=' + encodeURIComponent(q)
      + '&sort=' + sort + '&order=desc&per_page=' + PER_GH + '&page=' + S.page;
    var key = 'gh:' + url;

    var c = cacheGet(key);
    var task = c ? Promise.resolve(c) : api(url).then(function (d) { cacheSet(key, d); return d; });

    task.then(function (d) {
      S.busy = false;
      var arr = (d.items || []).map(fromGithub);
      S.items = S.items.concat(arr);
      dedupe();
      S.total = d.total_count || S.items.length;
      renderList();
      status('idle', 'READY / ' + num(S.total) + ' MATCH');
      refreshMore();
    }).catch(function (e) {
      S.busy = false;
      renderList();
      if (e.status === 403 || e.status === 422) {
        status('err', 'RATE LIMIT');
        renderError('GitHub 接口配额用完了。', '未登录状态下搜索接口是 10 次/分钟，等一分钟再点一次，或者先切到 Gitee 广场。',
          '先逛 Gitee', switchToGitee);
      } else {
        status('err', 'FAIL');
        renderError('请求失败：' + e.message, '检查网络，或者换个关键词。');
      }
      refreshMore();
    });
  }

  /* ---------------- 渲染 ---------------- */

  function renderSkeleton(n) {
    var g = $('stGrid');
    g.innerHTML = '';
    $('stEmpty').hidden = true;
    for (var i = 0; i < n; i++) {
      var c = el('div', 'st-card is-skel');
      var top = el('div', 'st-card-top');
      var av = el('div', 'st-avatar');
      av.appendChild(el('div', 'st-skel-line')).style.width = '18px';
      var nm = el('div', 'st-name');
      var l1 = el('div', 'st-skel-line'); l1.style.width = '62%';
      nm.appendChild(l1);
      top.appendChild(av); top.appendChild(nm);
      var d = el('div', 'st-desc');
      var l2 = el('div', 'st-skel-line'); l2.style.width = '92%'; l2.style.marginBottom = '6px';
      var l3 = el('div', 'st-skel-line'); l3.style.width = '70%';
      d.appendChild(l2); d.appendChild(l3);
      var f = el('div', 'st-card-foot');
      var l4 = el('div', 'st-skel-line'); l4.style.width = '40%';
      f.appendChild(l4);
      c.appendChild(top); c.appendChild(d); c.appendChild(f);
      g.appendChild(c);
    }
  }

  function renderError(title, hint, altText, altFn) {
    var box = $('stEmpty');
    box.hidden = false;
    box.innerHTML = '';
    var wrap = el('div', 'st-empty');
    wrap.appendChild(el('b', null, title));
    if (hint) wrap.appendChild(el('p', null, hint));
    var row = el('div', 'st-actions-row');
    row.style.justifyContent = 'center';
    var retry = el('button', 'st-btn', '重新加载');
    retry.type = 'button';
    retry.onclick = function () { reload(); };
    row.appendChild(retry);
    if (altText && altFn) {
      var alt = el('button', 'st-btn', altText);
      alt.type = 'button';
      alt.onclick = altFn;
      row.appendChild(alt);
    }
    wrap.appendChild(row);
    box.appendChild(wrap);
  }

  function switchToGithub() {
    S.plat = 'github';
    S.q = '';
    $('stQuery').value = '';
    syncTabs();
    syncChips();
    reload();
  }

  function switchToGitee() {
    S.plat = 'gitee';
    S.q = '';
    $('stQuery').value = '';
    syncTabs();
    syncChips();
    reload();
  }

  function applyFavUI(b, fav, it) {
    var on = isFav(it);
    b.classList.toggle('is-fav', on);
    fav.textContent = on ? '★' : '☆';
    fav.title = on ? '取消收藏（存在本机）' : '收藏到本机';
  }

  function card(it) {
    var b = el('button', 'st-card');
    b.type = 'button';
    b.setAttribute('data-plat', it.plat);
    b.setAttribute('aria-label', it.full + (it.lang ? '，' + it.lang : ''));

    var top = el('div', 'st-card-top');
    var av = el('div', 'st-avatar', (it.name || '?').charAt(0).toUpperCase());
    if (it.avatar) {
      var img = el('img');
      img.alt = '';
      img.loading = 'lazy';
      img.src = it.avatar;
      img.onerror = function () { try { av.removeChild(img); av.textContent = (it.name || '?').charAt(0).toUpperCase(); } catch (e) { } };
      av.textContent = '';
      av.appendChild(img);
    }
    var nm = el('span', 'st-name');
    if (it.owner) nm.appendChild(el('span', 'st-owner', it.owner + '/'));
    nm.appendChild(el('b', null, it.name));
    top.appendChild(av);
    top.appendChild(nm);

    var desc = el('p', 'st-desc' + (it.desc ? '' : ' is-empty'), it.desc || '作者没写简介');
    if (!it.desc) desc.setAttribute('data-empty', '1');

    var foot = el('div', 'st-card-foot');
    foot.appendChild(el('span', 'st-plat-tag', it.plat === 'gitee' ? 'GITEE' : 'GITHUB'));
    if (it.lang) {
      var lg = el('span', 'st-lang');
      var dot = el('i');
      dot.style.background = LANG_COLOR[it.lang] || 'var(--ink)';
      lg.appendChild(dot);
      lg.appendChild(document.createTextNode(it.lang));
      foot.appendChild(lg);
    }
    var st = el('span', 'st-star', '★' + num(it.stars));
    foot.appendChild(st);
    if (it.forks) foot.appendChild(el('span', 'st-fork', '⑂' + num(it.forks)));
    if (it.gvp) {
      var gv = el('span', 'st-badge', 'GVP');
      gv.setAttribute('data-t', 'gvp');
      foot.appendChild(gv);
    }
    foot.appendChild(el('span', 'st-when', ago(it.updated)));

    b.appendChild(top);
    b.appendChild(desc);
    b.appendChild(foot);

    // 收藏：卡片角上的小星，只点星不打开详情
    var fav = el('span', 'st-fav');
    fav.setAttribute('role', 'button');
    fav.setAttribute('tabindex', '0');
    fav.setAttribute('aria-label', '收藏 ' + it.full);
    fav.onclick = function (e) {
      if (e) { e.stopPropagation(); e.preventDefault(); }
      var on = toggleFav(it);
      fav.textContent = on ? '★' : '☆';
      fav.title = on ? '取消收藏（存在本机）' : '收藏到本机';
      b.classList.toggle('is-fav', on);
      syncFavCount();
      if (S.favOnly) renderList();   // 收藏视图里取消收藏，得把它摘掉
    };
    fav.onkeydown = function (e) {
      if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); e.stopPropagation(); fav.onclick(); }
    };
    b.appendChild(fav);
    applyFavUI(b, fav, it);

    // 卡片下沿的下载条：不点开抽屉也能把源码拿走
    var dlBar = el('span', 'st-card-dl');
    dlBar.setAttribute('role', 'button');
    dlBar.setAttribute('tabindex', '0');
    dlBar.setAttribute('data-plat', it.plat);
    dlBar.setAttribute('aria-label', '下载 ' + it.full + ' 的源码 ZIP');
    var mm = mirrorById(S.mirror);
    dlBar.textContent = '↓ 源码 ZIP' + (it.plat === 'github' && mm.gh ? ' · ' + mm.n : '');
    dlBar.onclick = function (e) {
      if (e) { e.stopPropagation(); e.preventDefault(); }
      startDownload(withMirror(zipUrl(it), S.mirror));
      toast('开始下载 · ' + it.full + '（' + (it.branch || (it.plat === 'gitee' ? 'master' : 'main')) + ' 分支）');
    };
    dlBar.onkeydown = function (e) {
      if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); e.stopPropagation(); dlBar.onclick(); }
    };
    b.appendChild(dlBar);

    b.onclick = function () { openDrawer(it); };
    return b;
  }

  // 站内点一下就开始下：借一个临时 a[download] 触发，不受弹窗拦截影响
  function startDownload(url) {
    try {
      var a = document.createElement('a');
      a.href = url;
      a.target = '_blank';
      a.rel = 'noopener noreferrer';
      document.body.appendChild(a);
      a.click();
      setTimeout(function () { try { document.body.removeChild(a); } catch (e) { } }, 0);
    } catch (e) {
      try { window.open(url, '_blank', 'noopener'); } catch (e2) { }
    }
  }

  function renderList() {
    var g = $('stGrid');
    var box = $('stEmpty');
    var all = sortItems(filterLocal(S.items));
    var list = all.slice(0, S.show);

    g.innerHTML = '';
    S.rendered = list;
    S.view = all.length;
    setCount(all.length);
    syncFavCount();
    updateChipCounts();

    if (!all.length) {
      box.hidden = false;
      box.innerHTML = '';
      if (S.favOnly) {
        var wf = el('div', 'st-empty');
        wf.appendChild(el('b', null, '收藏夹是空的'));
        wf.appendChild(el('p', null, '在卡片右上角点一下 ☆，项目就留在你这台机器上（清浏览器数据会一起没）。'));
        var out = el('button', 'st-btn', '看全部项目');
        out.type = 'button';
        out.onclick = function () { S.favOnly = false; syncChips(); S.show = 48; renderList(); };
        wf.appendChild(out);
        box.appendChild(wf);
      } else if (S.items.length === 0) {
        var wrap = el('div', 'st-empty');
        wrap.appendChild(el('b', null, '这一屏是空的'));
        wrap.appendChild(el('p', null, '换个分类，或者清掉搜索词再试一次。'));
        box.appendChild(wrap);
      } else {
        var w2 = el('div', 'st-empty');
        w2.appendChild(el('b', null, '没有匹配的项目'));
        w2.appendChild(el('p', null, '当前已载入 ' + S.items.length + ' 个项目，但没有一个符合「' + S.q + '」。'));
        var clr = el('button', 'st-btn', '清空搜索');
        clr.type = 'button';
        clr.onclick = function () { $('stQuery').value = ''; S.q = ''; S.show = 48; renderList(); };
        w2.appendChild(clr);
        box.appendChild(w2);
      }
      refreshMore();
      return;
    }

    box.hidden = true;
    var frag = document.createDocumentFragment();
    list.forEach(function (it) { frag.appendChild(card(it)); });
    g.appendChild(frag);
    refreshMore();

    // 从 #gh/owner/repo 进来的，数据到手就把详情摊开
    if (S.pendingOpen) {
      var want = String(S.pendingOpen).toLowerCase();
      for (var pi = 0; pi < S.items.length; pi++) {
        if (String(S.items[pi].full).toLowerCase() === want) {
          S.pendingOpen = null;
          openDrawer(S.items[pi], true);
          break;
        }
      }
    }
  }

  function hasMoreOrgs() {
    return pendingOrgs().length > 0;
  }

  function refreshMore() {
    var btn = $('stMore');
    var info = $('stMoreInfo');
    var hidden = Math.max(0, S.view - S.show);
    var canFetch = S.plat === 'github' ? (S.items.length < S.total) : hasMoreOrgs();

    if (S.favOnly) {
      btn.disabled = true;
      btn.textContent = '收藏视图';
      info.textContent = '本机收藏 ' + favCount() + ' 个，这屏里出现 ' + S.view + ' 个';
      return;
    }

    if (hidden > 0) {
      btn.disabled = false;
      btn.textContent = '继续展开（还有 ' + hidden + ' 个）';
    } else if (!S.items.length && !S.busy) {
      btn.disabled = true;
      btn.textContent = '暂无数据';
    } else if (canFetch) {
      btn.disabled = false;
      btn.textContent = '加载更多';
    } else {
      btn.disabled = true;
      btn.textContent = '已到底';
    }

    info.textContent = (S.items.length ? ('已显示 ' + Math.min(S.show, S.view) + ' / ') : '')
      + (S.plat === 'github'
        ? ('共 ' + num(S.total) + ' 个匹配')
        : ('已载入 ' + S.items.length + ' 个' + (S.org === 'all' ? '，' + (ORGS.length - pendingOrgs().length) + '/' + ORGS.length + ' 个组织' : '')));
  }

  /* ---------------- 无限滚动 ---------------- */

  var io = null;
  function setupInfinite() {
    var sentinel = $('stSentinel');
    if (!sentinel || !window.IntersectionObserver) return;
    io = new IntersectionObserver(function (entries) {
      for (var i = 0; i < entries.length; i++) {
        if (!entries[i].isIntersecting) continue;
        // 列表为空时不自动拉取：否则接口一失败就会原地反复请求，白烧配额
        if (!S.rendered.length) return;
        if (S.busy) return;
        if (Math.max(0, S.view - S.show) > 0 || (S.plat === 'github' ? S.items.length < S.total : hasMoreOrgs())) {
          loadMore();
        }
      }
    }, { rootMargin: '700px 0px' });
    io.observe(sentinel);
  }

  /* ---------------- 抽屉 ---------------- */

  function zipUrl(it) {
    var br = it.branch || (it.plat === 'gitee' ? 'master' : 'main');
    if (it.plat === 'gitee') {
      return 'https://gitee.com/' + it.full + '/repository/archive/' + encodeURIComponent(br) + '.zip';
    }
    return 'https://github.com/' + it.full + '/archive/refs/heads/' + encodeURIComponent(br) + '.zip';
  }

  function cloneUrl(it) {
    return it.plat === 'gitee'
      ? ('https://gitee.com/' + it.full + '.git')
      : ('https://github.com/' + it.full + '.git');
  }

  function metaCell(k, v) {
    var d = el('div');
    d.appendChild(el('small', null, k));
    d.appendChild(el('b', null, v || '—'));
    return d;
  }

  function openDrawer(it, keepHash) {
    S.sel = it;
    $('stDTitle').textContent = it.full;
    $('stDSub').textContent = (it.plat === 'gitee' ? 'GITEE' : 'GITHUB') + ' · ' + (it.gvp ? 'GVP 认证 · ' : '') + (it.branch || '');
    var body = $('stDBody');
    body.innerHTML = '';

    var mg = el('div', 'st-meta-grid');
    mg.appendChild(metaCell('LANGUAGE', it.lang || '未标注'));
    mg.appendChild(metaCell('STARS', '★ ' + num(it.stars)));
    mg.appendChild(metaCell('FORKS', '⑂ ' + num(it.forks)));
    mg.appendChild(metaCell('LICENSE', it.lic || '未声明'));
    mg.appendChild(metaCell('ISSUES', num(it.issues)));
    mg.appendChild(metaCell('UPDATED', ago(it.updated)));
    body.appendChild(mg);

    body.appendChild(el('p', 'st-desc-full', it.desc || '（作者没写项目简介）'));

    /* ---- 下载区：源码 / 版本，都在这个面板里点完，不落到外站页面 ---- */
    var dl = el('div', 'st-dl');
    dl.appendChild(el('small', 'st-dl-k', 'DOWNLOAD / 源码'));

    var zip = el('a', 'st-btn is-dark st-dl-main');
    zip.target = '_blank';
    zip.rel = 'noopener noreferrer';
    zip.setAttribute('data-raw', zipUrl(it));
    zip.onclick = function () {
      toast('开始下载 · ' + (it.branch || (it.plat === 'gitee' ? 'master' : 'main')) + ' 分支源码包');
    };
    dl.appendChild(zip);

    var chBar = el('div', 'st-ch');
    chBar.appendChild(el('small', 'st-ch-k', '通道'));
    MIRRORS.forEach(function (m) {
      var b = el('button', 'st-ch-btn', m.n);
      b.type = 'button';
      b.setAttribute('data-m', m.id);
      b.title = m.gh ? ('经 ' + m.n + ' 转一手，国内通常更容易通') : '直接从 github.com 取，最干净，但可能连不上';
      b.onclick = function () {
        S.mirror = m.id;
        try { localStorage.setItem(MIRROR_KEY, m.id); } catch (e) { }
        syncDl();
        updateCardDlLabels();
        toast('下载通道：' + m.n + (m.gh ? '（GitHub 走它）' : ''));
      };
      chBar.appendChild(b);
    });
    chBar.appendChild(el('span', 'st-ch-tip', ''));
    dl.appendChild(chBar);

    dl.appendChild(el('small', 'st-dl-k', 'VERSION / 按版本下载'));
    var relBtn = el('button', 'st-btn st-rel-btn', '载入发布版本 ▾');
    relBtn.type = 'button';
    var relBox = el('div', 'st-rel');
    relBox.hidden = true;
    relBtn.onclick = function () { toggleReleases(it, relBox, relBtn); };
    dl.appendChild(relBtn);
    dl.appendChild(relBox);

    dl.appendChild(el('div', 'st-hint', it.plat === 'gitee'
      ? '文件由 gitee.com 的归档 / 发布地址直接交给浏览器，本站不中转、不缓存。'
      : '文件由 github.com 的归档 / 发布地址直接交给浏览器，本站不中转、不缓存；直连不通就换上面的通道。'));
    body.appendChild(dl);

    function syncDl() {
      applyMirrorAll(dl);
      var m = mirrorById(S.mirror);
      zip.textContent = '↓ 下载源码 ZIP · ' + (m.gh ? m.n : '官方直连');
      var tip = chBar.querySelector('.st-ch-tip');
      if (tip) tip.textContent = it.plat === 'gitee' ? 'Gitee 国内直连，一般不用换' : '';
      var bs = chBar.querySelectorAll('.st-ch-btn');
      for (var i = 0; i < bs.length; i++) {
        var on = bs[i].getAttribute('data-m') === S.mirror;
        bs[i].classList.toggle('is-on', on);
        bs[i].setAttribute('aria-pressed', on ? 'true' : 'false');
      }
    }
    syncDl();

    /* ---- 次要操作 ---- */
    var acts = el('div', 'st-actions');
    var row = el('div', 'st-actions-row');
    var home = el('a', 'st-btn', '项目主页 ↗');
    home.href = it.html;
    home.target = '_blank';
    home.rel = 'noopener noreferrer';
    home.title = '外站页面，国内可能打不开；下载不用去这里';
    row.appendChild(home);

    var cp = el('button', 'st-btn', '复制克隆地址');
    cp.type = 'button';
    cp.onclick = function () {
      var txt = cloneUrl(it);
      var done = function () { cp.textContent = '已复制'; toast('克隆地址已复制：' + txt); setTimeout(function () { cp.textContent = '复制克隆地址'; }, 1600); };
      if (navigator.clipboard && navigator.clipboard.writeText) {
        navigator.clipboard.writeText(txt).then(done, function () { fallbackCopy(txt, done); });
      } else fallbackCopy(txt, done);
    };
    row.appendChild(cp);

    var fv = el('button', 'st-btn', isFav(it) ? '★ 已收藏' : '☆ 收藏');
    fv.type = 'button';
    fv.onclick = function () {
      var on = toggleFav(it);
      fv.textContent = on ? '★ 已收藏' : '☆ 收藏';
      syncFavCount();
      if (S.favOnly) renderList();
    };
    row.appendChild(fv);
    acts.appendChild(row);
    body.appendChild(acts);

    var rl = el('small', 'st-hint', 'README');
    body.appendChild(rl);
    var pre = el('div', 'st-readme is-empty', '正在读 README…');
    body.appendChild(pre);
    body.appendChild(el('div', 'st-hint', '内容来自上游仓库，仅作预览，不改一字。'));

    loadReadme(it, pre);

    $('stDrawer').classList.add('is-on');
    $('stDrawer').setAttribute('aria-hidden', 'false');
    $('stScrim').classList.add('is-on');
    document.body.style.overflow = 'hidden';
    $('stDBody').scrollTop = 0;
    if (!keepHash) setHash(it);
    try { $('stDClose').focus(); } catch (e) { }
  }

  /* 地址栏记一笔，方便把某个项目直接发给别人：store.html#gh/owner/repo */
  function setHash(it) {
    try {
      var h = '#' + (it.plat === 'github' ? 'gh' : 'ge') + '/' + it.full;
      if (location.hash !== h) history.replaceState(null, '', h);
    } catch (e) { }
  }

  function clearHash() {
    try {
      if (location.hash) history.replaceState(null, '', location.pathname + location.search);
    } catch (e) { }
  }

  // 抽屉里按 ← → 翻上一个 / 下一个，省得关掉再找
  function stepDrawer(dir) {
    if (!S.sel) return;
    var list = S.rendered || [];
    if (list.length < 2) return;
    var idx = -1;
    for (var i = 0; i < list.length; i++) {
      if (favKey(list[i]) === favKey(S.sel)) { idx = i; break; }
    }
    if (idx < 0) return;
    var next = (idx + dir + list.length) % list.length;
    openDrawer(list[next]);
  }

  function fallbackCopy(txt, cb) {
    try {
      var ta = document.createElement('textarea');
      ta.value = txt;
      ta.style.position = 'fixed';
      ta.style.opacity = '0';
      document.body.appendChild(ta);
      ta.select();
      document.execCommand('copy');
      document.body.removeChild(ta);
      cb();
    } catch (e) { }
  }

  function closeDrawer() {
    $('stDrawer').classList.remove('is-on');
    $('stDrawer').setAttribute('aria-hidden', 'true');
    $('stScrim').classList.remove('is-on');
    document.body.style.overflow = '';
    S.sel = null;
    clearHash();
  }

  /* ---------------- 按版本下载 ---------------- */

  function tagZip(it, tag) {
    var t = encodeURIComponent(tag || '');
    return it.plat === 'gitee'
      ? 'https://gitee.com/' + it.full + '/repository/archive/' + t + '.zip'
      : 'https://github.com/' + it.full + '/archive/refs/tags/' + t + '.zip';
  }

  function assetRow(name, url, size, count, extraCls) {
    var row = el('a', 'st-rel-asset' + (extraCls ? ' ' + extraCls : ''));
    row.href = withMirror(url, S.mirror);
    row.setAttribute('data-raw', url);
    row.target = '_blank';
    row.rel = 'noopener noreferrer';
    row.title = '点击直接交给浏览器下载：' + name;
    row.appendChild(el('span', 'st-rel-an', name));
    if (size) row.appendChild(el('span', 'st-size', fmtSize(size)));
    if (count) row.appendChild(el('span', 'st-size is-dl', '↓' + num(count)));
    return row;
  }

  function renderReleases(it, box, list) {
    box.innerHTML = '';
    if (!list.length) {
      box.appendChild(el('div', 'st-hint', '这个项目没发布过版本。上面的源码 ZIP 就是最新分支，够用。'));
      return;
    }
    list.forEach(function (r, i) {
      var item = el('div', 'st-rel-item');
      var head = el('div', 'st-rel-head');
      head.appendChild(el('b', null, r.tag_name || r.name || '未命名版本'));
      if (i === 0 && !r.prerelease) head.appendChild(el('em', 'st-rel-tag', '最新'));
      if (r.prerelease) head.appendChild(el('em', 'st-rel-tag is-pre', '预览'));
      head.appendChild(el('span', 'st-rel-date', ago(r.published_at || r.created_at)));
      item.appendChild(head);

      var assets = r.assets || r.attach_files || [];
      var shown = 0;
      for (var k = 0; k < assets.length; k++) {
        var a = assets[k] || {};
        var u = a.browser_download_url || a.download_url || a.url || '';
        if (!u) continue;
        item.appendChild(assetRow(a.name || a.filename || '附件', u, a.size, a.download_count));
        shown++;
      }
      if (!shown) item.appendChild(el('div', 'st-hint', '这个版本没传二进制附件，只有源码。'));

      if (r.tag_name) {
        item.appendChild(assetRow('源码 · ' + r.tag_name + '（zip）', tagZip(it, r.tag_name), 0, 0, 'is-src'));
      }
      box.appendChild(item);
    });
  }

  function toggleReleases(it, box, btn) {
    if (box.getAttribute('data-for') === favKey(it) && box.getAttribute('data-done') === '1') {
      box.hidden = !box.hidden;
      btn.textContent = box.hidden ? '载入发布版本 ▾' : '收起版本 ▴';
      return;
    }
    btn.disabled = true;
    btn.textContent = '读取版本…';
    box.hidden = false;
    box.innerHTML = '';
    box.appendChild(el('div', 'st-hint', '正在读发布记录…'));

    var url = it.plat === 'gitee'
      ? GE + '/repos/' + it.full + '/releases?per_page=6'
      : GH + '/repos/' + it.full + '/releases?per_page=6';
    var key = 'rel:' + it.plat + ':' + it.full;
    var c = cacheGet(key);
    (c ? Promise.resolve(c) : api(url).then(function (d) { cacheSet(key, d); return d; }))
      .then(function (list) {
        btn.disabled = false;
        btn.textContent = '收起版本 ▴';
        box.setAttribute('data-for', favKey(it));
        box.setAttribute('data-done', '1');
        renderReleases(it, box, Array.isArray(list) ? list : []);
      })
      .catch(function (e) {
        btn.disabled = false;
        btn.textContent = '重试载入版本';
        box.innerHTML = '';
        box.appendChild(el('div', 'st-hint', '版本没读到：' + (e.message || '接口拒绝') + '。'
          + ((e.status === 403 || e.status === 401) ? '匿名额度用完了，等一会儿再点一次。' : '')));
      });
  }

  /* README 轻渲染：先整体转义，再只认几种最稳的语法。
     上游内容一律当纯文本进来，标签全部是我们自己拼的，不会执行仓库里的 HTML。 */
  function escHtml(s) {
    return String(s).replace(/[&<>"']/g, function (c) {
      return { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c];
    });
  }

  function mdLite(raw) {
    var t = escHtml(raw);
    var blocks = [];
    // 先把代码块抽走，免得里面的 # 和 * 被当成标题/粗体
    t = t.replace(/```[a-zA-Z0-9+#-]*\n?([\s\S]*?)```/g, function (_, code) {
      blocks.push('<span class="md-code">' + code.replace(/\n$/, '') + '</span>');
      return '\u0000B' + (blocks.length - 1) + '\u0000';
    });

    t = t.replace(/^\s{0,3}(#{1,6})\s+(.*)$/gm, function (_, h, txt) {
      var lvl = h.length <= 2 ? 'h3' : (h.length === 3 ? 'h4' : 'h5');
      return '<' + lvl + '>' + txt.replace(/\s*#+\s*$/, '') + '</' + lvl + '>';
    });
    t = t.replace(/\*\*([^*\n]{1,80})\*\*/g, '<b>$1</b>');
    t = t.replace(/__([^_\n]{1,80})__/g, '<b>$1</b>');
    t = t.replace(/`([^`\n]{1,80})`/g, '<code>$1</code>');
    t = t.replace(/!\[[^\]]*\]\([^)]*\)/g, '');                    // 图片留白，不做外链
    t = t.replace(/\[\s*\]\([^)]*\)/g, '');                        // 徽章被去掉后剩下的空链接，一并清掉
    t = t.replace(/\[([^\]]{0,60})\]\(([^)]+)\)/g, '$1');           // 链接退成文字
    t = t.replace(/^\s{0,3}[-*+]\s+(.*)$/gm, '<li>$1</li>');
    t = t.replace(/^\s{0,3}(?:&gt;|>)\s?/gm, '');
    t = t.replace(/\[!(IMPORTANT|NOTE|WARNING|TIP|CAUTION)\]/gi, '<em class="md-call">$1</em>');
    t = t.replace(/^\s{0,3}(?:-{3,}|\*{3,})\s*$/gm, '');           // 分隔线丢掉

    // 列表项连续成串
    t = t.replace(/(?:<li>[\s\S]*?<\/li>\s*)+/g, function (m) { return '<ul>' + m + '</ul>'; });

    t = t.split(/\n{2,}/).map(function (p) {
      p = p.trim();
      if (!p) return '';
      if (/^<(h3|h4|h5|ul)/.test(p) || /^\u0000B\d+\u0000$/.test(p)) return p;
      return '<p>' + p.replace(/\n/g, '<br>') + '</p>';
    }).join('');

    t = t.replace(/\u0000B(\d+)\u0000/g, function (_, i) { return blocks[Number(i)] || ''; });
    return t;
  }

  function loadReadme(it, pre) {
    var url = it.plat === 'gitee'
      ? (GE + '/repos/' + it.full + '/readme')
      : (GH + '/repos/' + it.full + '/readme');
    var key = 'rm:' + it.plat + ':' + it.full;
    var c = cacheGet(key);
    var task = c ? Promise.resolve(c) : api(url).then(function (d) { cacheSet(key, d); return d; });

    task.then(function (d) {
      var txt = b64utf8(d && d.content) || '';
      if (!txt) {
        pre.textContent = '这个仓库没有 README，或者接口没返回内容。';
        pre.classList.add('is-empty');
        return;
      }
      txt = txt.replace(/\r\n/g, '\n');
      if (txt.length > 3000) txt = txt.slice(0, 3000) + '\n\n…（已截断，完整内容请看项目主页）';
      pre.innerHTML = mdLite(txt);
      pre.classList.remove('is-empty');
    }).catch(function (e) {
      pre.textContent = 'README 没读到：' + e.message;
      pre.classList.add('is-empty');
    });
  }

  /* ---------------- 工具条 ---------------- */

  function buildChips() {
    var box = $('stChips');
    box.innerHTML = '';

    // 收藏开关：两个平台都有
    var fc = chip('★ 我的收藏', S.favOnly, function () {
      if (!favCount() && !S.favOnly) { toast('还没收藏过项目：点卡片右上角的 ☆ 就存到本机了'); return; }
      S.favOnly = !S.favOnly;
      S.show = 48;
      syncChips();
      renderList();
      if (S.favOnly) {
        var n = favCount();
        toast('只看收藏 · 本机共 ' + n + ' 个' + (S.rendered.length ? '' : '，当前这屏里没有'));
      }
    });
    fc.setAttribute('data-fav', '1');
    fc.appendChild(el('em', 'st-chip-n', String(favCount())));
    box.appendChild(fc);
    box.appendChild(el('i', 'st-chip-sep'));

    // 每个分类后面挂「已载入」数量，不做假数据，只数手上真有的
    var counts = {};
    S.items.forEach(function (it) {
      var k = S.plat === 'gitee' ? String(it.owner || '').toLowerCase() : String(it.lang || '');
      counts[k] = (counts[k] || 0) + 1;
    });

    if (S.plat === 'gitee') {
      var all = chip('全部组织', S.org === 'all', function () {
        S.org = 'all'; S.show = 48; syncChips(); reload();
      }, 'all');
      box.appendChild(all);
      ORGS.forEach(function (o) {
        var n = counts[o.id.toLowerCase()] || 0;
        var c = chip(o.n, S.org === o.id, function () {
          S.org = o.id; S.show = 48; syncChips(); reload();
        }, o.id.toLowerCase());
        c.title = o.d + (n ? ' · 已载入 ' + n + ' 个' : ' · 还没载入');
        if (n) c.appendChild(el('em', 'st-chip-n', String(n)));
        box.appendChild(c);
      });
    } else {
      var allL = chip('全语言', S.lang === 'all', function () {
        S.lang = 'all'; S.show = 48; syncChips(); reload();
      }, 'all');
      box.appendChild(allL);
      LANGS.forEach(function (l) {
        if (l === 'all') return;
        var n = counts[l] || 0;
        var c = chip(l, S.lang === l, function () {
          S.lang = l; S.show = 48; syncChips(); reload();
        }, l);
        if (n) c.appendChild(el('em', 'st-chip-n', String(n)));
        box.appendChild(c);
      });
    }
  }

  function updateChipCounts() {
    var box = $('stChips');
    if (!box) return;
    var counts = {};
    S.items.forEach(function (it) {
      var k = S.plat === 'gitee' ? String(it.owner || '').toLowerCase() : String(it.lang || '');
      counts[k] = (counts[k] || 0) + 1;
    });
    var nodes = box.querySelectorAll('.st-chip[data-k]');
    for (var i = 0; i < nodes.length; i++) {
      var k = nodes[i].getAttribute('data-k');
      var n = k === 'all' ? S.items.length : (counts[k] || 0);
      var em = nodes[i].querySelector('.st-chip-n');
      if (n) {
        if (!em) { em = el('em', 'st-chip-n'); nodes[i].appendChild(em); }
        em.textContent = String(n);
      } else if (em) {
        em.parentNode.removeChild(em);
      }
    }
  }

  function syncFavCount() {
    var c = $('stChips') && document.querySelector('#stChips .st-chip[data-fav]');
    if (!c) return;
    var n = favCount();
    var em = c.querySelector('.st-chip-n');
    if (em) em.textContent = String(n);
    else if (n) c.appendChild(el('em', 'st-chip-n', String(n)));
    c.setAttribute('aria-pressed', S.favOnly ? 'true' : 'false');
  }

  function chip(text, on, fn, key) {
    var b = el('button', 'st-chip', text);
    b.type = 'button';
    if (key != null) b.setAttribute('data-k', key);
    b.setAttribute('aria-pressed', on ? 'true' : 'false');
    b.onclick = fn;
    return b;
  }

  function syncChips() {
    buildChips();
    setView();
  }

  function syncTabs() {
    $('stTabGitee').setAttribute('aria-selected', S.plat === 'gitee' ? 'true' : 'false');
    $('stTabGithub').setAttribute('aria-selected', S.plat === 'github' ? 'true' : 'false');
    $('stQuery').placeholder = S.plat === 'gitee'
      ? '在已载入项目里过滤，或贴 owner/repo 直查'
      : '关键词、owner/repo，或 stars:>5000 这类限定';
    setPlatName();
    setView();
  }

  function reload() {
    S.page = 1;
    S.total = 0;
    var q = $('stQuery').value.trim();
    S.q = q;

    if (isRepoPath(q)) {
      if (S.plat === 'github') { loadGithub(true, q); return; }
      // Gitee 精确直查
      S.busy = true;
      S.items = [];
      renderSkeleton(3);
      status('busy', 'LOOKUP / ' + q);
      var key = 'ge:repo:' + q.toLowerCase();
      var c = cacheGet(key);
      (c ? Promise.resolve(c) : api(GE + '/repos/' + q).then(function (d) { cacheSet(key, d); return d; }))
        .then(function (d) {
          S.busy = false;
          S.items = [fromGitee(d)];
          S.total = 1;
          renderList();
          status('idle', 'READY / 1 REPO');
          refreshMore();
        }).catch(function (e) {
          S.busy = false;
          renderList();
          status('warn', 'NOT FOUND');
          renderError('Gitee 上找不到 ' + q, '确认 owner/repo 拼写；私有仓库匿名读不到。');
          refreshMore();
        });
      return;
    }

    if (S.plat === 'gitee') {
      // Gitee 没有匿名全站搜索：手上已经有货就只在这批里筛，别为了一次筛选再烧两次配额
      if (S.items.length) {
        S.busy = false;
        S.show = 48;
        renderList();
        status('idle', S.q ? ('FILTER / ' + S.view + ' HIT') : ('READY / ' + S.items.length + ' REPOS'));
        if (S.q) toast('在已载入的 ' + S.items.length + ' 个项目里筛出 ' + S.view + ' 个；要扩大范围，点下面的「加载更多」把别的组织也拉进来');
        return;
      }
      loadGitee(true);
      return;
    }
    loadGithub(true);
  }

  function loadMore() {
    var hidden = Math.max(0, S.view - S.show);
    if (hidden > 0) { S.show += 48; renderList(); return; }
    if (S.busy) return;
    if (S.plat === 'gitee') {
      if (isRepoPath(S.q)) return;
      loadGitee(false);
    } else {
      if (S.items.length >= S.total) return;
      S.page += 1;
      loadGithub(false);
    }
  }

  /* ---------------- 绑定 ---------------- */

  function boot() {
    S.mirror = savedMirror();

    $('stTabGitee').onclick = function () {
      if (S.plat === 'gitee') return;
      S.plat = 'gitee'; S.q = ''; $('stQuery').value = '';
      S.autoTried = false;
      syncTabs(); syncChips(); reload();
    };
    $('stTabGithub').onclick = function () {
      if (S.plat === 'github') return;
      S.plat = 'github'; S.q = ''; $('stQuery').value = '';
      S.autoTried = false;
      syncTabs(); syncChips(); reload();
    };
    $('stSearchBtn').onclick = function () { reload(); };
    $('stQuery').addEventListener('keydown', function (e) {
      if (e.key === 'Enter') { e.preventDefault(); reload(); }
    });
    var inputTimer = null;
    $('stQuery').addEventListener('input', function () {
      // 边打边在当前这批里筛；回车才去请求接口
      var v = $('stQuery').value.trim();
      if (isRepoPath(v)) return;
      S.q = v;
      S.show = 48;
      if (inputTimer) clearTimeout(inputTimer);
      inputTimer = setTimeout(function () {
        if (S.rendered.length || S.items.length) renderList();
      }, 120);
    });
    $('stSort').onchange = function () {
      S.sort = $('stSort').value;
      if (S.plat === 'gitee') { renderList(); }
      else reload();
    };
    $('stMore').onclick = function () { loadMore(); };
    $('stDClose').onclick = closeDrawer;
    $('stScrim').onclick = closeDrawer;

    // 回到顶部
    var top = $('stTop');
    if (top) {
      top.onclick = function () { window.scrollTo({ top: 0, behavior: 'smooth' }); };
      var onScroll = function () {
        if (window.pageYOffset > 760) top.classList.add('is-on');
        else top.classList.remove('is-on');
      };
      window.addEventListener('scroll', onScroll, { passive: true });
      onScroll();
    }

    document.addEventListener('keydown', function (e) {
      if (e.key === 'Escape' && S.sel) { closeDrawer(); return; }
      if (S.sel && (e.key === 'ArrowLeft' || e.key === 'ArrowRight')) {
        e.preventDefault();
        stepDrawer(e.key === 'ArrowRight' ? 1 : -1);
        return;
      }
      var tag = (document.activeElement && document.activeElement.tagName) || '';
      var typing = tag === 'INPUT' || tag === 'TEXTAREA' || tag === 'SELECT';
      if (e.key === '/' && !typing && !S.sel) {
        e.preventDefault();
        $('stQuery').focus();
        $('stQuery').select();
      }
    });

    // 可分享的地址：store.html?p=github&q=cli&sort=updated
    var qs = (location.search || '').replace(/^\?/, '');
    if (qs) {
      var pair = qs.split('&');
      for (var i = 0; i < pair.length; i++) {
        var kv = pair[i].split('=');
        var k = decodeURIComponent(kv[0] || '');
        var v = decodeURIComponent((kv[1] || '').replace(/\+/g, ' '));
        if (k === 'p' || k === 'plat') {
          if (v === 'github' || v === 'gh') S.plat = 'github';
          if (v === 'gitee' || v === 'ge') S.plat = 'gitee';
        } else if (k === 'q' && v) {
          S.q = v;
          $('stQuery').value = v;
        } else if (k === 'sort' && v) {
          S.sort = v;
          try { $('stSort').value = v; } catch (e) { }
        }
      }
    }

    // #gh/owner/repo 这类链接直接落到那个项目
    var hm = /^#(gh|ge)\/([\w.\-]+\/[\w.\-]+)$/.exec(location.hash || '');
    if (hm) {
      S.plat = hm[1] === 'ge' ? 'gitee' : 'github';
      S.q = hm[2];
      $('stQuery').value = hm[2];
      S.pendingOpen = hm[2];
    }

    setupInfinite();
    syncTabs();
    buildChips();

    if (isRepoPath(S.q)) { reload(); return; }
    if (S.plat === 'github') loadGithub(true);
    else loadGitee(true);
  }

  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', boot);
  else boot();
})();
