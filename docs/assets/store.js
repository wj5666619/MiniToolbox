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
    sel: null
  };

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
    var q = S.q.trim().toLowerCase();
    if (!q) return list;
    var parts = q.split(/\s+/);
    return list.filter(function (it) {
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

  function card(it) {
    var b = el('button', 'st-card');
    b.type = 'button';
    b.setAttribute('data-plat', it.plat);
    b.setAttribute('aria-label', it.full + (it.lang ? '，' + it.lang : ''));

    b.appendChild(el('span', 'st-plat-tag', it.plat === 'gitee' ? 'GITEE' : 'GITHUB'));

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
    b.onclick = function () { openDrawer(it); };
    return b;
  }

  function renderList() {
    var g = $('stGrid');
    var box = $('stEmpty');
    var all = sortItems(filterLocal(S.items));
    var list = all.slice(0, S.show);

    g.innerHTML = '';
    S.view = all.length;
    setCount(all.length);

    if (!all.length) {
      if (S.items.length === 0) {
        box.hidden = false;
        box.innerHTML = '';
        var wrap = el('div', 'st-empty');
        wrap.appendChild(el('b', null, '这一屏是空的'));
        wrap.appendChild(el('p', null, '换个分类，或者清掉搜索词再试一次。'));
        box.appendChild(wrap);
      } else {
        box.hidden = false;
        box.innerHTML = '';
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
  }

  function hasMoreOrgs() {
    return pendingOrgs().length > 0;
  }

  function refreshMore() {
    var btn = $('stMore');
    var info = $('stMoreInfo');
    var hidden = Math.max(0, S.view - S.show);
    var canFetch = S.plat === 'github' ? (S.items.length < S.total) : hasMoreOrgs();

    if (hidden > 0) {
      btn.disabled = false;
      btn.textContent = '再看 ' + Math.min(48, hidden) + ' 个';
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

  function openDrawer(it) {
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

    var acts = el('div', 'st-actions');
    var zip = el('a', 'st-btn is-dark', '下载源码 ZIP');
    zip.href = zipUrl(it);
    zip.target = '_blank';
    zip.rel = 'noopener noreferrer';
    acts.appendChild(zip);

    var row = el('div', 'st-actions-row');
    var home = el('a', 'st-btn', '打开项目主页');
    home.href = it.html;
    home.target = '_blank';
    home.rel = 'noopener noreferrer';
    row.appendChild(home);

    var cp = el('button', 'st-btn', '复制克隆地址');
    cp.type = 'button';
    cp.onclick = function () {
      var txt = cloneUrl(it);
      var done = function () { cp.textContent = '已复制'; setTimeout(function () { cp.textContent = '复制克隆地址'; }, 1600); };
      if (navigator.clipboard && navigator.clipboard.writeText) {
        navigator.clipboard.writeText(txt).then(done, function () { fallbackCopy(txt, done); });
      } else fallbackCopy(txt, done);
    };
    row.appendChild(cp);
    acts.appendChild(row);

    if (it.plat === 'github') {
      var mir = el('div', 'st-actions-row');
      ['gh-proxy.com', 'ghfast.top', 'gh-proxy.org'].forEach(function (host) {
        var a = el('a', 'st-btn', host.split('.')[0]);
        a.href = 'https://' + host + '/' + zipUrl(it);
        a.target = '_blank';
        a.rel = 'noopener noreferrer';
        a.title = '走 ' + host + ' 加速下载同一份 ZIP';
        mir.appendChild(a);
      });
      acts.appendChild(mir);
    }
    body.appendChild(acts);

    body.appendChild(el('div', 'st-hint', it.plat === 'gitee'
      ? 'ZIP 由 gitee.com 归档接口直接给出（' + (it.branch || 'master') + ' 分支），浏览器自己下，不经过本站。'
      : 'ZIP 由 github.com 归档接口直接给出（' + (it.branch || 'main') + ' 分支）；国内拉不动时点下面三个加速前缀。'));

    var rl = el('small', 'st-hint', 'README');
    body.appendChild(rl);
    var pre = el('pre', 'st-readme is-empty', '正在读 README…');
    body.appendChild(pre);
    body.appendChild(el('div', 'st-hint', '内容来自上游仓库，仅作预览，不改一字。'));

    loadReadme(it, pre);

    $('stDrawer').classList.add('is-on');
    $('stDrawer').setAttribute('aria-hidden', 'false');
    $('stScrim').classList.add('is-on');
    document.body.style.overflow = 'hidden';
    try { $('stDClose').focus(); } catch (e) { }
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
      pre.textContent = txt;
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
    if (S.plat === 'gitee') {
      box.appendChild(chip('全部组织', S.org === 'all', function () {
        S.org = 'all'; syncChips(); reload();
      }));
      ORGS.forEach(function (o) {
        var c = chip(o.n, S.org === o.id, function () {
          S.org = o.id; syncChips(); reload();
        });
        c.title = o.d;
        box.appendChild(c);
      });
    } else {
      box.appendChild(chip('全语言', S.lang === 'all', function () {
        S.lang = 'all'; syncChips(); reload();
      }));
      LANGS.forEach(function (l) {
        if (l === 'all') return;
        var c = chip(l, S.lang === l, function () {
          S.lang = l; syncChips(); reload();
        });
        box.appendChild(c);
      });
    }
  }

  function chip(text, on, fn) {
    var b = el('button', 'st-chip', text);
    b.type = 'button';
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

    if (S.plat === 'gitee') loadGitee(true);
    else loadGithub(true);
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
    $('stTabGitee').onclick = function () {
      if (S.plat === 'gitee') return;
      S.plat = 'gitee'; S.q = ''; $('stQuery').value = '';
      syncTabs(); syncChips(); reload();
    };
    $('stTabGithub').onclick = function () {
      if (S.plat === 'github') return;
      S.plat = 'github'; S.q = ''; $('stQuery').value = '';
      syncTabs(); syncChips(); reload();
    };
    $('stSearchBtn').onclick = function () { reload(); };
    $('stQuery').addEventListener('keydown', function (e) {
      if (e.key === 'Enter') { e.preventDefault(); reload(); }
    });
    $('stSort').onchange = function () {
      S.sort = $('stSort').value;
      if (S.plat === 'gitee') { renderList(); }
      else reload();
    };
    $('stMore').onclick = function () { loadMore(); };
    $('stDClose').onclick = closeDrawer;
    $('stScrim').onclick = closeDrawer;
    document.addEventListener('keydown', function (e) {
      if (e.key === 'Escape' && S.sel) closeDrawer();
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

    syncTabs();
    buildChips();
    if (S.plat === 'github') loadGithub(true);
    else loadGitee(true);
  }

  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', boot);
  else boot();
})();
