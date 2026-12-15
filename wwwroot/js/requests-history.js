$(function () {
    const $app = $('#requestsHistoryApp');
    if (!$app.length) return;

    const dataUrl = $app.data('dataUrl');
    if (!dataUrl) return;

    const pollMs = parseInt($app.data('pollInterval'), 10) || 15000;
    const validTabs = ['clubs', 'stadiums', 'matches'];

    let activeTab = normalizeTab($app.data('initialTab'));
    let dataByTab = { clubs: [], stadiums: [], matches: [] };
    let pageItemsByTab = { clubs: [], stadiums: [], matches: [] };
    let pageByTab = { clubs: 1, stadiums: 1, matches: 1 };
    let sizeByTab = { clubs: 10, stadiums: 10, matches: 10 };
    const loadedTabs = new Set();
    let isFetching = false;

    function normalizeTab(tab) {
        const clean = String(tab || '').toLowerCase().trim();
        return validTabs.includes(clean) ? clean : 'clubs';
    }

    function esc(val) {
        return $('<div>').text(val == null ? '' : String(val)).html();
    }

    function resolveImg(url, fallback) {
        if (typeof url !== 'string') return fallback;
        const clean = $.trim(url);
        if (!clean || clean.toLowerCase() === 'null') return fallback;
        if (clean.startsWith('/')) return clean;
        if (/^https?:\/\//i.test(clean)) return clean;
        return fallback;
    }

    function statusHtml(status) {
        const clean = String(status || 'Pending');
        const lower = clean.toLowerCase();
        if (lower === 'approved') return '<span class="status-approved fw-semibold"><span class="status-dot"></span>Approved</span>';
        if (lower === 'rejected') return '<span class="status-rejected fw-semibold"><span class="status-dot"></span>Rejected</span>';
        if (lower === 'canceled' || lower === 'cancelled') return '<span class="status-canceled fw-semibold"><span class="status-dot"></span>Canceled</span>';
        return '<span class="status-pending fw-semibold"><span class="status-dot"></span>' + esc(clean) + '</span>';
    }

    function buildRow(tab, item, rowIndex) {
        const isMatch = tab === 'matches';
        const isStadium = tab === 'stadiums';

        const cells = isMatch
            ? [
                '<td class="font-monospace text-light fw-bold">' + esc(item.code) + '</td>',
                '<td class="fw-semibold text-white">' + esc(item.homeClub) + '</td>',
                '<td class="fw-semibold text-white">' + esc(item.awayClub) + '</td>',
                '<td>' + esc(item.stadiumName) + '</td>',
                '<td>' + esc(item.schedule) + '</td>',
                '<td>' + esc(item.reviewedDate) + '</td>',
                '<td>' + statusHtml(item.status) + '</td>'
            ]
            : isStadium
                ? [
                    '<td class="font-monospace text-light fw-bold">' + esc(item.code) + '</td>',
                    '<td>' + esc(item.username) + '</td>',
                    '<td class="fw-semibold text-white">' + esc(item.name) + '</td>',
                    '<td>' + esc(item.capacityText) + '</td>',
                    '<td>' + esc(item.submittedDate) + '</td>',
                    '<td>' + esc(item.reviewedDate) + '</td>',
                    '<td>' + statusHtml(item.status) + '</td>'
                ]
                : [
                    '<td class="font-monospace text-light fw-bold">' + esc(item.code) + '</td>',
                    '<td>' + esc(item.username) + '</td>',
                    '<td class="fw-semibold text-white">' + esc(item.name) + '</td>',
                    '<td>' + esc(item.submittedDate) + '</td>',
                    '<td>' + esc(item.reviewedDate) + '</td>',
                    '<td>' + esc(item.reviewedBy) + '</td>',
                    '<td>' + statusHtml(item.status) + '</td>'
                ];

        return (
            '<tr style="cursor:pointer;" data-bs-toggle="modal" data-bs-target="#viewRequestModal" ' +
            'data-tab="' + esc(tab) + '" data-row-index="' + rowIndex + '">' +
            cells.join('') +
            '</tr>'
        );
    }

    function renderStatusRow(tab, contentHtml) {
        $('.req-tab-panel[data-panel="' + tab + '"] tbody').html(
            '<tr><td colspan="7" class="text-center py-4">' + contentHtml + '</td></tr>'
        );
    }

    function renderPagination($pager, page, totalPages) {
        if (totalPages <= 1) {
            $pager.html('');
            return;
        }

        let html = '<a href="#" class="figma-page-btn ' + (page === 1 ? 'disabled' : '') + '" data-page="' + Math.max(1, page - 1) + '"><i class="bi bi-chevron-left"></i></a>';
        for (let i = 1; i <= totalPages; i++) {
            html += '<a href="#" class="figma-page-btn ' + (i === page ? 'active' : '') + '" data-page="' + i + '">' + i + '</a>';
        }
        html += '<a href="#" class="figma-page-btn ' + (page === totalPages ? 'disabled' : '') + '" data-page="' + Math.min(totalPages, page + 1) + '"><i class="bi bi-chevron-right"></i></a>';
        $pager.html(html);
    }

    function renderTab(tab) {
        const items = Array.isArray(dataByTab[tab]) ? dataByTab[tab] : [];
        const pageSize = sizeByTab[tab] || 10;
        const $panel = $('.req-tab-panel[data-panel="' + tab + '"]');
        const $tbody = $panel.find('tbody');
        const $tableWrap = $panel.find('.req-table-wrap');
        const $empty = $panel.find('.req-empty');
        const $pagerBar = $panel.find('.req-pager-bar');

        if (!items.length) {
            pageItemsByTab[tab] = [];
            $tbody.empty();
            $tableWrap.addClass('d-none');
            $pagerBar.addClass('d-none');
            $empty.removeClass('d-none');
            return;
        }

        $empty.addClass('d-none');
        $tableWrap.removeClass('d-none');
        $pagerBar.removeClass('d-none');

        const totalPages = Math.max(1, Math.ceil(items.length / pageSize));
        if (pageByTab[tab] > totalPages) pageByTab[tab] = totalPages;
        const page = pageByTab[tab];

        const slice = items.slice((page - 1) * pageSize, page * pageSize);
        pageItemsByTab[tab] = slice;

        $tbody.html(slice.map((item, idx) => buildRow(tab, item, idx)).join(''));
        renderPagination($panel.find('.req-pager'), page, totalPages);
    }

    function setActiveTab(tab) {
        activeTab = normalizeTab(tab);
        $('#requestsTabs .nav-link').each(function () {
            $(this).toggleClass('active', normalizeTab($(this).data('tab')) === activeTab);
        });
        $('.req-tab-panel').each(function () {
            $(this).toggleClass('d-none', $(this).data('panel') !== activeTab);
        });

        if (loadedTabs.has(activeTab)) {
            renderTab(activeTab);
        } else if (isFetching) {
            renderStatusRow(activeTab, '<span class="text-muted"><span class="spinner-border spinner-border-sm text-warning me-2"></span>Loading requests...</span>');
        } else {
            fetchAllRequests(true);
        }
    }

    async function fetchAllRequests(showLoading) {
        if (isFetching) return;
        isFetching = true;
        const requestedTab = activeTab;

        if (showLoading && !loadedTabs.has(requestedTab)) {
            renderStatusRow(requestedTab, '<span class="text-muted"><span class="spinner-border spinner-border-sm text-warning me-2"></span>Loading requests...</span>');
        }

        try {
            const res = await AjaxHelper.post(dataUrl, { tab: requestedTab }, { $scope: $app });
            if (res && res.success) {
                const responseTab = normalizeTab(res.tab || requestedTab);
                dataByTab[responseTab] = Array.isArray(res[responseTab]) ? res[responseTab] : [];
                loadedTabs.add(responseTab);
                if (responseTab === activeTab) renderTab(responseTab);
            } else if (!loadedTabs.has(requestedTab)) {
                renderStatusRow(requestedTab, '<span class="text-danger">Failed to load requests.</span>');
            }
        } catch (err) {
            if (!loadedTabs.has(requestedTab)) {
                const code = err && err.status ? ' (HTTP ' + esc(err.status) + ')' : '';
                renderStatusRow(requestedTab, '<span class="text-danger">Failed to load requests' + code + '.</span>');
            }
        } finally {
            isFetching = false;
            if (activeTab !== requestedTab && !loadedTabs.has(activeTab)) fetchAllRequests(true);
        }
    }

    $('#requestsTabs .nav-link').on('click', function (e) {
        e.preventDefault();
        setActiveTab($(this).data('tab'));
    });

    $('.req-pager').on('click', '.figma-page-btn', function (e) {
        e.preventDefault();
        if ($(this).hasClass('disabled')) return;
        const p = parseInt($(this).data('page'), 10);
        if (!isNaN(p) && p >= 1) {
            pageByTab[activeTab] = p;
            renderTab(activeTab);
        }
    });

    $('.req-rows-select').on('change', function () {
        sizeByTab[activeTab] = parseInt($(this).val(), 10) || 10;
        pageByTab[activeTab] = 1;
        renderTab(activeTab);
    });

    $('#refreshRequestsBtn').on('click', function () {
        fetchAllRequests(true);
    });

    $('#viewRequestModal').on('show.bs.modal', function (event) {
        const $trigger = $(event.relatedTarget);
        if (!$trigger || !$trigger.length) return;

        const tab = normalizeTab($trigger.data('tab') || activeTab);
        const rowIndex = parseInt($trigger.data('rowIndex'), 10);
        const item = (pageItemsByTab[tab] || [])[rowIndex];
        if (!item) return;

        const isMatch = tab === 'matches';
        const isStadium = tab === 'stadiums';

        const displayName = isMatch ? (item.homeClub + ' vs ' + item.awayClub) : item.name;
        const displayDate = isMatch ? item.schedule : item.submittedDate;
        const displayDesc = isMatch
            ? ((item.note || '') + '\nStadium: ' + (item.stadiumName || '-') + ' (' + (item.stadiumLocation || '-') + ')').trim()
            : item.description;
        const rawLogo = isMatch ? item.stadiumImg : item.logo;

        $('#modalNameLabel').text(isMatch ? 'Matchup' : (isStadium ? 'Stadium Name' : 'Club Name'));
        $('#modalDateLabel').text(isMatch ? 'Match Schedule' : 'Requested Date');
        $('#modalRequestedBy').text(item.username || '-');
        $('#modalClubName').text(displayName || '-');
        $('#modalDate').text(displayDate || '-');
        $('#modalDescription').text(displayDesc || 'No description provided.');
        $('#modalStatus').text(item.status || 'Pending');

        const reason = item.reason ?? item.rejectedReason;
        const hasReason = typeof reason === 'string' && $.trim(reason) !== '' && reason.toLowerCase() !== 'null';
        $('#modalReason').text(hasReason ? reason : '');
        $('#modalReasonContainer').toggleClass('d-none', !hasReason);

        const fallbackImg = isMatch ? '/images/default-stadium.png' : '/images/no-logo.png';
        $('#modalLogoImg').attr('src', resolveImg(rawLogo, fallbackImg));
    });

    setActiveTab(activeTab);

    const poller = AjaxHelper.poll(() => fetchAllRequests(false), pollMs);
    $(window).on('beforeunload', () => poller.stop());
});
