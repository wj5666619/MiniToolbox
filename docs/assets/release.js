/* ============================================================
   RELEASE DESK / 09 · GitHub Release 扫描与归档
   静态站能力边界：
   - 只调用 GitHub 公开 API，不经过任何自建代理；
   - 不伪造线路测速、分片进度或断点续传；
   - 浏览器下载由用户逐项确认，归档脚本可离线执行。
   ============================================================ */

(function () {
  'use strict';

  var API = 'https://api.github.com';
  var MAX_REPOS = 6;
  var PER_PAGE = 6;
  var DEFAULT_REPOS = [
    'wj5666619/MiniToolbox',
    'Hypostasis-Cat/HypoMux',
    'ziyuanhuishequ/release-downloader'
  ];

  var PLATFORMS = [
    { id: 'all', label: '全部', short: 'ALL' },
    { id: 'windows', label: 'Windows', short: 'WIN' },
    { id: 'macos', label: 'macOS', short: 'MAC' },
    { id: 'linux', label: 'Linux', short: 'LNX' },
    { id: 'android', label: 'Android', short: 'APK' },
    { id: 'other', label: '其他', short: 'ETC' }
  ];

  var state = {
    repos: [],
    releases: [],
    assets: [],
    selected: new Set(),
    filter: 'all',
    query: '',
    scanning: false,
    rateRemaining: null,
    rateLimit: null
  };

  var nodes = {};

  function $(id) { return document.getElementById(id); }

  function cacheNodes() {
    nodes.repoInput = $('rdRepoInput');
    nodes.latestOnly = $('rdLatestOnly');
    nodes.stableOnly = $('rdStableOnly');
    nodes.scan = $('rdScan');
    nodes.clear = $('rdClear');
    nodes.shellStatus = $('rdShellStatus');
    nodes.statusText = $('rdStatusText');
    nodes.sourceCount = $('rdSourceCount');
    nodes.releaseCount = $('rdReleaseCount');
    nodes.assetCount = $('rdAssetCount');
    nodes.selectedMetric = $('rdSelectedMetric');
    nodes.telemetrySources = $('rdTelemetrySources');
    nodes.telemetryReleases = $('rdTelemetryReleases');
    nodes.telemetryAssets = $('rdTelemetryAssets');
    nodes.telemetrySelected = $('rdTelemetrySelected');
    nodes.tabs = $('rdTabs');
    nodes.search = $('rdSearch');
    nodes.selectVisible = $('rdSelectVisible');
    nodes.selectNone = $('rdSelectNone');
    nodes.rows = $('rdRows');
    nodes.table = $('rdTable');
    nodes.tableWrap = $('rdTableWrap');
    nodes.empty = $('rdEmpty');
    nodes.emptyTitle = $('rdEmptyTitle');
    nodes.emptyCopy = $('rdEmptyCopy');
    nodes.emptyAction = $('rdEmptyAction');
    nodes.loading = $('rdLoading');
    nodes.loadingText = $('rdLoadingText');
    nodes.selCount = $('rdSelCount');
    nodes.selSize = $('rdSelSize');
    nodes.download = $('rdDownload');
    nodes.aria = $('rdAria');
    nodes.script = $('rdScript');
    nodes.toast = $('rdToast');
    nodes.rate = $('rdApiRate');
  }

  function init() {
    cacheNodes();
    if (!nodes.repoInput || !nodes.scan) return;

    buildTabs();
    bindEvents();
    updateTelemetry();
    updateRateLabel();
    updateSelectionUI();
    showEmpty('还没有扫描', '左侧填入 GitHub 仓库，或载入三个参考项目。扫描后在这里勾选资源、批量下载或导出归档脚本。', '载入参考仓库', 'demo');

    var params = new URLSearchParams(window.location.search);
    var preset = params.get('repos') || params.get('repo');
    if (preset) {
      nodes.repoInput.value = preset.split(',').join('\n');
      scan();
    }
  }

  function bindEvents() {
    nodes.scan.addEventListener('click', scan);
    nodes.clear.addEventListener('click', clearSources);
    nodes.search.addEventListener('input', function () {
      state.query = nodes.search.value.trim().toLowerCase();
      renderRows();
    });
    nodes.latestOnly.addEventListener('change', function () {
      if (state.assets.length && !state.scanning) toast('选项已改变，重新扫描后生效。');
    });
    nodes.stableOnly.addEventListener('change', function () {
      if (state.assets.length && !state.scanning) toast('选项已改变，重新扫描后生效。');
    });
    nodes.repoInput.addEventListener('keydown', function (event) {
      if ((event.ctrlKey || event.metaKey) && event.key === 'Enter') {
        event.preventDefault();
        scan();
      }
    });

    nodes.selectVisible.addEventListener('click', function () {
      visibleAssets().forEach(function (asset) { state.selected.add(asset.id); });
      renderRows();
      updateSelectionUI();
    });
    nodes.selectNone.addEventListener('click', function () {
      state.selected.clear();
      renderRows();
      updateSelectionUI();
    });

    nodes.rows.addEventListener('change', function (event) {
      var checkbox = event.target.closest('.rd-check');
      if (!checkbox) return;
      var id = checkbox.getAttribute('data-id');
      if (!id) return;
      if (checkbox.checked) state.selected.add(id);
      else state.selected.delete(id);
      var row = checkbox.closest('tr');
      if (row) row.classList.toggle('-selected', checkbox.checked);
      updateSelectionUI();
    });

    nodes.download.addEventListener('click', downloadSelected);
    nodes.aria.addEventListener('click', copyAria2);
    nodes.script.addEventListener('click', exportScript);

    nodes.empty.addEventListener('click', function (event) {
      var action = event.target.closest('#rdEmptyAction');
      if (!action) return;
      if (action.getAttribute('data-mode') === 'demo') {
        nodes.repoInput.value = DEFAULT_REPOS.join('\n');
        scan();
      } else {
        state.filter = 'all';
        state.query = '';
        nodes.search.value = '';
        buildTabs();
        renderRows();
      }
    });

    document.querySelectorAll('[data-demo]').forEach(function (button) {
      if (button.id === 'rdEmptyAction') return;
      button.addEventListener('click', function () {
        nodes.repoInput.value = DEFAULT_REPOS.join('\n');
        scan();
      });
    });

    window.addEventListener('online', function () {
      if (state.assets.length === 0) setStatus('ready', 'READY / ONLINE');
    });
    window.addEventListener('offline', function () {
      setStatus('error', 'OFFLINE / 网络已断开');
    });
  }

  function setStatus(kind, text) {
    if (!nodes.shellStatus) return;
    nodes.shellStatus.classList.remove('scanning', 'error');
    if (kind === 'scanning') nodes.shellStatus.classList.add('scanning');
    if (kind === 'error') nodes.shellStatus.classList.add('error');
    nodes.statusText.textContent = text;
  }

  function buildTabs() {
    if (!nodes.tabs) return;
    nodes.tabs.textContent = '';
    PLATFORMS.forEach(function (platform) {
      var count = platform.id === 'all'
        ? state.assets.length
        : state.assets.filter(function (asset) { return asset.platform === platform.id; }).length;

      var button = document.createElement('button');
      button.type = 'button';
      button.className = 'rd-tab';
      button.setAttribute('data-filter', platform.id);
      button.setAttribute('aria-pressed', state.filter === platform.id ? 'true' : 'false');
      button.appendChild(document.createTextNode(platform.label));

      var badge = document.createElement('i');
      badge.textContent = String(count);
      button.appendChild(badge);

      button.addEventListener('click', function () {
        state.filter = platform.id;
        Array.prototype.forEach.call(nodes.tabs.children, function (child) {
          child.setAttribute('aria-pressed', child === button ? 'true' : 'false');
        });
        renderRows();
      });

      nodes.tabs.appendChild(button);
    });
  }

  function parseRepos(raw) {
    var found = [];
    var seen = Object.create(null);
    var re = /(?:github\.com[/:]|git@github\.com:)?([A-Za-z0-9_.-]+)\/([A-Za-z0-9_.-]+)/g;
    var match;
    while ((match = re.exec(raw)) !== null) {
      var owner = match[1];
      var name = match[2].replace(/\.git$/i, '').replace(/[),.;]+$/g, '');
      if (!owner || !name) continue;
      if (owner === 'github.com' || owner === 'www') continue;
      var repo = owner + '/' + name;
      if (seen[repo.toLowerCase()]) continue;
      seen[repo.toLowerCase()] = true;
      found.push(repo);
    }
    return found;
  }

  function scan() {
    if (state.scanning) return;

    var repos = parseRepos(nodes.repoInput.value);
    if (!repos.length) {
      toast('没有识别到仓库。请按 owner/repo 每行一个填写。', true);
      nodes.repoInput.focus();
      return;
    }
    if (repos.length > MAX_REPOS) {
      toast('一次最多扫描 ' + MAX_REPOS + ' 个仓库；已截取前 ' + MAX_REPOS + ' 个。', true);
      repos = repos.slice(0, MAX_REPOS);
    }

    state.scanning = true;
    state.repos = repos;
    state.releases = [];
    state.assets = [];
    state.selected.clear();
    state.filter = 'all';
    state.query = '';
    if (nodes.search) nodes.search.value = '';
    nodes.scan.disabled = true;
    nodes.scan.textContent = '扫描中…';
    nodes.loading.classList.add('on');
    nodes.empty.hidden = true;
    nodes.tableWrap.hidden = true;
    setStatus('scanning', 'SCANNING / 0 OF ' + repos.length);
    updateTelemetry();
    updateSelectionUI();
    buildTabs();

    var errors = [];
    var requests = repos.map(function (repo, index) {
      return function () {
        nodes.loadingText.textContent = '正在读取 ' + repo + ' · ' + (index + 1) + ' / ' + repos.length;
        setStatus('scanning', 'SCANNING ' + (index + 1) + ' / ' + repos.length + ' · ' + repo);
        return fetchRepo(repo)
          .then(function (result) {
            state.releases = state.releases.concat(result.releases);
            state.assets = state.assets.concat(result.assets);
          })
          .catch(function (error) {
            errors.push({ repo: repo, message: error.message, status: error.status });
          });
      };
    });

    requests.reduce(function (chain, request) {
      return chain.then(request);
    }, Promise.resolve()).then(function () {
      state.assets.forEach(function (asset, index) {
        asset.id = String(index) + '|' + asset.repo + '|' + asset.tag + '|' + asset.name;
      });

      state.scanning = false;
      nodes.scan.disabled = false;
      nodes.scan.textContent = '扫描 Release';
      nodes.loading.classList.remove('on');

      updateTelemetry();
      buildTabs();
      renderRows();
      updateSelectionUI();

      if (state.assets.length) {
        setStatus('ready', state.assets.length + ' ASSETS / ' + state.repos.length + ' SOURCES');
        if (errors.length) {
          toast('部分仓库读取失败：' + errors.map(function (item) { return item.repo; }).join('、'), true);
        } else {
          toast('已收拢 ' + state.releases.length + ' 个 Release、' + state.assets.length + ' 个资源。');
        }
      } else {
        setStatus('error', 'NO ASSETS / 没有可下载资源');
        showEmpty(
          '没有抓到资源',
          errors.length
            ? '读取失败：' + errors.map(function (item) { return item.repo + '（' + errorLabel(item.status) + '）'; }).join('；')
            : '这些仓库没有公开 Release，或 Release 中没有附件。',
          '重新载入示例',
          'demo'
        );
        if (errors.length) toast('读取失败：' + errors[0].message, true);
      }
    }).catch(function (error) {
      state.scanning = false;
      nodes.scan.disabled = false;
      nodes.scan.textContent = '扫描 Release';
      nodes.loading.classList.remove('on');
      setStatus('error', 'SCAN FAILED');
      showEmpty('扫描失败', error.message || '未知错误', '重试', 'demo');
      toast('扫描失败：' + (error.message || '未知错误'), true);
    });
  }

  function fetchRepo(repo) {
    var latestOnly = nodes.latestOnly.checked;
    var stableOnly = nodes.stableOnly.checked;
    var primary = latestOnly ? '/releases/latest' : '/releases?per_page=' + PER_PAGE;

    return api(API + '/repos/' + repo + primary)
      .then(function (payload) {
        var releases = latestOnly ? [payload] : payload;
        if (latestOnly && stableOnly && payload.prerelease) {
          throw makeError('该仓库最新 Release 是预览版，已跳过。', 204);
        }
        return normalizeReleases(repo, releases, stableOnly);
      })
      .catch(function (error) {
        if (latestOnly && error.status === 404) {
          return api(API + '/repos/' + repo + '/releases?per_page=1')
            .then(function (payload) {
              if (!Array.isArray(payload) || !payload.length) {
                throw makeError('该仓库还没有公开 Release。', 404);
              }
              return normalizeReleases(repo, payload, stableOnly);
            });
        }
        throw error;
      });
  }

  function normalizeReleases(repo, releases, stableOnly) {
    var normalized = [];
    var assets = [];

    releases.forEach(function (release) {
      if (!release || !release.tag_name) return;
      if (stableOnly && release.prerelease) return;
      if (!Array.isArray(release.assets) || !release.assets.length) return;

      normalized.push({
        repo: repo,
        tag: release.tag_name,
        name: release.name || release.tag_name,
        publishedAt: release.published_at || '',
        prerelease: !!release.prerelease
      });

      release.assets.forEach(function (asset) {
        if (!asset || !asset.name || !asset.browser_download_url) return;
        assets.push({
          repo: repo,
          tag: release.tag_name,
          releaseName: release.name || release.tag_name,
          publishedAt: release.published_at || '',
          prerelease: !!release.prerelease,
          name: asset.name,
          size: Number(asset.size) || 0,
          url: asset.browser_download_url,
          platform: detectPlatform(asset.name)
        });
      });
    });

    return { releases: normalized, assets: assets };
  }

  function api(url) {
    return fetch(url, {
      headers: { 'Accept': 'application/vnd.github+json' },
      cache: 'no-store'
    }).then(function (response) {
      var remaining = response.headers.get('X-RateLimit-Remaining');
      var limit = response.headers.get('X-RateLimit-Limit');
      if (remaining !== null) {
        state.rateRemaining = remaining;
        state.rateLimit = limit;
        updateRateLabel();
      }
      if (!response.ok) {
        var message = '请求失败（HTTP ' + response.status + '）';
        if (response.status === 404) message = '仓库不存在，或没有公开 Release。';
        if (response.status === 403) message = 'GitHub API 触发限流，请稍后再试。';
        throw makeError(message, response.status);
      }
      return response.json();
    }).catch(function (error) {
      if (error && error.name === 'ApiError') throw error;
      throw makeError('网络请求失败，请检查连接或稍后重试。', 0);
    });
  }

  function makeError(message, status) {
    var error = new Error(message);
    error.name = 'ApiError';
    error.status = status || 0;
    return error;
  }

  function errorLabel(status) {
    if (status === 404) return '不存在/无Release';
    if (status === 403) return 'API限流';
    if (status === 204) return '无正式版';
    return '网络失败';
  }

  function detectPlatform(name) {
    var lower = name.toLowerCase();
    if (/(source|src)[-_.]|[-_.](source|src)(?:[-_.]|$)/i.test(lower)) return 'other';
    if (/(android|\.apk|\.aab|\.xapk)(?:$|[-_.])/i.test(lower)) return 'android';
    if (/(macos|mac-osx|darwin|osx|apple|\.dmg|\.pkg|\.app)(?:$|[-_.])/i.test(lower)) return 'macos';
    if (/(windows|win32|win64|win-x64|win-arm64|\.exe|\.msi|setup)(?:$|[-_.])/i.test(lower)) return 'windows';
    if (/(linux|\.appimage|\.deb|\.rpm|\.snap|\.flatpak)(?:$|[-_.])/i.test(lower)) return 'linux';
    return 'other';
  }

  function platformLabel(id) {
    var found = PLATFORMS.filter(function (platform) { return platform.id === id; })[0];
    return found ? found.label : '其他';
  }

  function visibleAssets() {
    return state.assets.filter(function (asset) {
      if (state.filter !== 'all' && asset.platform !== state.filter) return false;
      if (!state.query) return true;
      var haystack = (asset.name + ' ' + asset.repo + ' ' + asset.tag + ' ' + asset.releaseName).toLowerCase();
      return haystack.indexOf(state.query) !== -1;
    });
  }

  function renderRows() {
    if (!nodes.rows) return;
    var visible = visibleAssets();
    nodes.rows.textContent = '';

    if (nodes.table) nodes.table.hidden = visible.length === 0;
    if (nodes.tableWrap) nodes.tableWrap.hidden = visible.length === 0;

    if (!visible.length) {
      if (state.assets.length) {
        showEmpty(
          '没有匹配的资源',
          '当前平台或关键词没有命中。清空筛选条件后再看一次。',
          '清空筛选',
          'reset'
        );
      } else if (!state.scanning) {
        showEmpty(
          '还没有扫描',
          '左侧填入 GitHub 仓库，或载入三个参考项目。扫描后在这里勾选资源、批量下载或导出归档脚本。',
          '载入参考仓库',
          'demo'
        );
      }
      updateSelectionUI();
      return;
    }

    nodes.empty.hidden = true;
    var fragment = document.createDocumentFragment();

    visible.forEach(function (asset) {
      var row = document.createElement('tr');
      row.className = 'rd-row' + (state.selected.has(asset.id) ? ' -selected' : '');
      row.setAttribute('data-asset-id', asset.id);

      var cellCheck = document.createElement('td');
      var checkbox = document.createElement('input');
      checkbox.type = 'checkbox';
      checkbox.className = 'rd-check';
      checkbox.checked = state.selected.has(asset.id);
      checkbox.setAttribute('data-id', asset.id);
      checkbox.setAttribute('aria-label', '选择 ' + asset.name);
      cellCheck.appendChild(checkbox);
      row.appendChild(cellCheck);

      var cellAsset = document.createElement('td');
      var assetWrap = document.createElement('div');
      assetWrap.className = 'rd-asset';
      var title = document.createElement('b');
      title.textContent = asset.name;
      assetWrap.appendChild(title);
      if (asset.prerelease) {
        var pre = document.createElement('span');
        pre.className = 'rd-prerelease';
        pre.textContent = 'PRE';
        title.appendChild(pre);
      }
      var meta = document.createElement('span');
      meta.textContent = asset.repo + ' · ' + asset.tag + (asset.publishedAt ? ' · ' + formatDate(asset.publishedAt) : '');
      assetWrap.appendChild(meta);
      cellAsset.appendChild(assetWrap);
      row.appendChild(cellAsset);

      var cellPlatform = document.createElement('td');
      var chip = document.createElement('span');
      chip.className = 'rd-chip -' + asset.platform;
      chip.textContent = platformLabel(asset.platform);
      cellPlatform.appendChild(chip);
      row.appendChild(cellPlatform);

      var cellSize = document.createElement('td');
      cellSize.className = 'rd-size';
      cellSize.textContent = formatBytes(asset.size);
      row.appendChild(cellSize);

      var cellLink = document.createElement('td');
      cellLink.className = 'rd-link-cell';
      var link = document.createElement('a');
      link.className = 'rd-mini';
      link.href = asset.url;
      link.target = '_blank';
      link.rel = 'noopener noreferrer';
      link.textContent = '下载';
      link.setAttribute('download', asset.name);
      cellLink.appendChild(link);
      row.appendChild(cellLink);

      fragment.appendChild(row);
    });

    nodes.rows.appendChild(fragment);
    updateSelectionUI();
  }

  function showEmpty(title, copy, actionLabel, mode) {
    if (!nodes.empty) return;
    nodes.empty.hidden = false;
    if (nodes.tableWrap) nodes.tableWrap.hidden = true;
    nodes.emptyTitle.textContent = title;
    nodes.emptyCopy.textContent = copy;
    nodes.emptyAction.textContent = actionLabel;
    nodes.emptyAction.setAttribute('data-mode', mode);
    nodes.emptyAction.hidden = false;
  }

  function updateTelemetry() {
    if (nodes.sourceCount) nodes.sourceCount.textContent = String(state.repos.length);
    if (nodes.releaseCount) nodes.releaseCount.textContent = String(state.releases.length);
    if (nodes.assetCount) nodes.assetCount.textContent = String(state.assets.length);
    if (nodes.telemetrySources) nodes.telemetrySources.textContent = String(state.repos.length);
    if (nodes.telemetryReleases) nodes.telemetryReleases.textContent = String(state.releases.length);
    if (nodes.telemetryAssets) nodes.telemetryAssets.textContent = String(state.assets.length);
    updateSelectionUI();
  }

  function updateSelectionUI() {
    var selectedAssets = state.assets.filter(function (asset) { return state.selected.has(asset.id); });
    var total = selectedAssets.reduce(function (sum, asset) { return sum + asset.size; }, 0);

    if (nodes.selCount) nodes.selCount.textContent = String(selectedAssets.length);
    if (nodes.selSize) nodes.selSize.textContent = formatBytes(total);
    if (nodes.selectedMetric) nodes.selectedMetric.textContent = formatBytes(total);
    if (nodes.telemetrySelected) nodes.telemetrySelected.textContent = formatBytes(total);

    var disabled = selectedAssets.length === 0;
    [nodes.download, nodes.aria, nodes.script].forEach(function (button) {
      if (button) button.disabled = disabled;
    });
  }

  function downloadSelected() {
    var selectedAssets = state.assets.filter(function (asset) { return state.selected.has(asset.id); });
    if (!selectedAssets.length) {
      toast('先勾选至少一个资源。', true);
      return;
    }

    selectedAssets.forEach(function (asset, index) {
      window.setTimeout(function () {
        var link = document.createElement('a');
        link.href = asset.url;
        link.download = asset.name;
        link.rel = 'noopener';
        document.body.appendChild(link);
        link.click();
        link.remove();
      }, index * 900);
    });

    toast('已提交 ' + selectedAssets.length + ' 个下载。若浏览器询问“多文件下载”，请允许。');
  }

  function copyAria2() {
    var selectedAssets = state.assets.filter(function (asset) { return state.selected.has(asset.id); });
    if (!selectedAssets.length) return;

    var lines = selectedAssets.map(function (asset) {
      var dir = 'MT-Releases/' + safeSegment(asset.repo.split('/')[0]) + '/' + safeSegment(asset.repo.split('/')[1]) + '/' + asset.platform;
      return 'aria2c -c -x 8 -s 8 --dir="' + dir + '" -o="' + safeSegment(asset.name) + '" "' + asset.url + '"';
    });

    copyText(lines.join('\n'), '已复制 ' + lines.length + ' 条 aria2 命令。可自行调整分片数。');
  }

  function exportScript() {
    var selectedAssets = state.assets.filter(function (asset) { return state.selected.has(asset.id); });
    if (!selectedAssets.length) return;

    var lines = [];
    lines.push('# MiniToolbox Release Desk · 归档脚本');
    lines.push('# 生成时间：' + new Date().toISOString());
    lines.push('# 用法：保存为 .ps1，在目标目录右键“使用 PowerShell 运行”。');
    lines.push('$ErrorActionPreference = "Stop"');
    lines.push('$root = Join-Path $PSScriptRoot "MT-Releases"');
    lines.push('$items = @(');
    selectedAssets.forEach(function (asset) {
      lines.push('  @{');
      lines.push('    repo = ' + psQuote(asset.repo));
      lines.push('    platform = ' + psQuote(asset.platform));
      lines.push('    name = ' + psQuote(asset.name));
      lines.push('    url = ' + psQuote(asset.url));
      lines.push('  }');
    });
    lines.push(')');
    lines.push('foreach ($item in $items) {');
    lines.push('  $parts = $item.repo.Split("/")');
    lines.push('  $dir = Join-Path $root (Join-Path $parts[0] (Join-Path $parts[1] $item.platform))');
    lines.push('  New-Item -ItemType Directory -Force -Path $dir | Out-Null');
    lines.push('  $out = Join-Path $dir $item.name');
    lines.push('  Write-Host "-> $($item.name)"');
    lines.push('  Invoke-WebRequest -Uri $item.url -OutFile $out -UseBasicParsing');
    lines.push('}');
    lines.push('Write-Host "完成：$root"');

    var content = lines.join('\r\n') + '\r\n';
    var blob = new Blob([content], { type: 'text/plain;charset=utf-8' });
    var url = URL.createObjectURL(blob);
    var link = document.createElement('a');
    var stamp = new Date().toISOString().slice(0, 10).replace(/-/g, '');
    link.href = url;
    link.download = 'MT-Release-' + stamp + '.ps1';
    document.body.appendChild(link);
    link.click();
    link.remove();
    window.setTimeout(function () { URL.revokeObjectURL(url); }, 1000);

    toast('已导出 PowerShell 归档脚本，共 ' + selectedAssets.length + ' 个资源。');
  }

  function psQuote(value) {
    return "'" + String(value).replace(/'/g, "''") + "'";
  }

  function safeSegment(value) {
    return String(value).replace(/[\\/:*?"<>|]/g, '_').replace(/\s+/g, ' ');
  }

  function copyText(text, successMessage) {
    if (navigator.clipboard && window.isSecureContext) {
      navigator.clipboard.writeText(text).then(function () {
        toast(successMessage);
      }).catch(function () {
        fallbackCopy(text, successMessage);
      });
      return;
    }
    fallbackCopy(text, successMessage);
  }

  function fallbackCopy(text, successMessage) {
    var area = document.createElement('textarea');
    area.value = text;
    area.setAttribute('readonly', '');
    area.style.position = 'fixed';
    area.style.left = '-9999px';
    document.body.appendChild(area);
    area.select();
    var ok = false;
    try { ok = document.execCommand('copy'); } catch (error) { ok = false; }
    area.remove();

    if (ok) {
      toast(successMessage);
      return;
    }

    downloadText(text, 'MT-aria2-' + stamp() + '.txt');
    toast('剪贴板不可用，已改为下载 aria2 命令文件。', true);
  }

  function downloadText(text, filename) {
    var blob = new Blob([text], { type: 'text/plain;charset=utf-8' });
    var url = URL.createObjectURL(blob);
    var link = document.createElement('a');
    link.href = url;
    link.download = filename;
    document.body.appendChild(link);
    link.click();
    link.remove();
    window.setTimeout(function () { URL.revokeObjectURL(url); }, 1000);
  }

  function stamp() {
    return new Date().toISOString().slice(0, 10).replace(/-/g, '');
  }

  function updateRateLabel() {
    if (!nodes.rate) return;
    if (state.rateRemaining === null) {
      nodes.rate.textContent = 'API 限额将在首次扫描后显示';
      return;
    }
    nodes.rate.textContent = 'GitHub API 剩余 ' + state.rateRemaining + (state.rateLimit ? ' / ' + state.rateLimit : '') + ' 次';
  }

  function clearSources() {
    if (state.scanning) return;
    nodes.repoInput.value = '';
    state.repos = [];
    state.releases = [];
    state.assets = [];
    state.selected.clear();
    state.filter = 'all';
    state.query = '';
    nodes.search.value = '';
    setStatus('ready', 'READY / 0 SOURCES');
    updateTelemetry();
    buildTabs();
    showEmpty(
      '还没有扫描',
      '左侧填入 GitHub 仓库，或载入三个参考项目。扫描后在这里勾选资源、批量下载或导出归档脚本。',
      '载入参考仓库',
      'demo'
    );
    updateSelectionUI();
    toast('已清空当前清单。');
  }

  function formatBytes(bytes) {
    if (!bytes || bytes < 0) return '0 B';
    var units = ['B', 'KB', 'MB', 'GB'];
    var index = 0;
    var value = bytes;
    while (value >= 1024 && index < units.length - 1) {
      value /= 1024;
      index += 1;
    }
    var digits = index === 0 ? 0 : value >= 10 ? 1 : 2;
    return value.toFixed(digits).replace(/\.0+$/, '') + ' ' + units[index];
  }

  function formatDate(value) {
    var date = new Date(value);
    if (isNaN(date.getTime())) return '';
    var year = date.getFullYear();
    var month = String(date.getMonth() + 1).padStart(2, '0');
    var day = String(date.getDate()).padStart(2, '0');
    return year + '-' + month + '-' + day;
  }

  var toastTimer = null;
  function toast(message, bad) {
    if (!nodes.toast) return;
    nodes.toast.textContent = message;
    nodes.toast.classList.toggle('-bad', !!bad);
    nodes.toast.classList.add('on');
    window.clearTimeout(toastTimer);
    toastTimer = window.setTimeout(function () {
      nodes.toast.classList.remove('on');
    }, 4200);
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', init);
  } else {
    init();
  }
})();
