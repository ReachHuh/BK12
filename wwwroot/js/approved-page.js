$(function () {
    const $app = $('#approvedPageApp');
    if (!$app.length) return;

    if (!window.AjaxHelper) {
        console.error('AjaxHelper is not defined before approved-page.js.');
        return;
    }

    const matchUrl = $app.attr('data-match-url');
    const editBaseUrl = $app.attr('data-edit-match-url');
    const validTabs = ['clubs', 'stadiums', 'matches'];

    function setApprovedTab(tab) {
        const clean = String(tab || '').toLowerCase().trim();
        const active = validTabs.includes(clean) ? clean : 'clubs';

        $('#approvedTabs .nav-link').each(function () {
            const btnTab = String($(this).attr('data-tab') || '').toLowerCase().trim();
            $(this).toggleClass('active', btnTab === active);
        });

        $('.approved-tab-panel').each(function () {
            const panelName = String($(this).attr('data-panel') || '').toLowerCase().trim();
            const isMatchPanel = panelName === active;
            $(this).toggleClass('d-none', !isMatchPanel).toggle(isMatchPanel);
        });

        if (window.AdminTablePager) {
            window.AdminTablePager.enhance($('.approved-tab-panel[data-panel="' + active + '"]')[0]);
        }
    }

    $('#approvedTabs').on('click', '.nav-link', function (e) {
        e.preventDefault();
        setApprovedTab($(this).attr('data-tab'));
    });

    $(document).on('click', '.match-details-btn', async function () {
        const matchId = parseInt($(this).attr('data-match-id'), 10);
        if (!matchId || !matchUrl) return;

        try {
            const data = await AjaxHelper.postJson(matchUrl, { id: matchId }, { $scope: $app });
            if (data && data.success) {
                $('#modalUser').text(data.requestedBy || '-');
                $('#modalApprovedBy').text(data.approvedBy || '-');
                $('#modalDate').text(data.dateStr || '-');
                $('#modalTime').text(data.timeStr || '-');
                $('#modalStatus').text(data.status || '-');

                $('#modalHomeClub').text(data.homeClubName || '-');
                $('#modalHomeLogo').attr('src', data.homeClubLogo || '/images/default-club.png');

                $('#modalAwayClub').text(data.awayClubName || '-');
                $('#modalAwayLogo').attr('src', data.awayClubLogo || '/images/default-club.png');

                $('#modalStadium').text(data.stadiumName || '-');
                $('#modalStadiumLocation').text(data.stadiumLocation || '-');
                $('#modalStadiumImg').attr('src', data.stadiumImg || '/images/default-stadium.png');

                $('#modalNote').text(data.note || 'No notes');

                const isUpcoming = String(data.status || '').trim().toLowerCase() === 'upcoming';
                const editHref = isUpcoming && editBaseUrl
                    ? editBaseUrl + (editBaseUrl.includes('?') ? '&' : '?') + 'id=' + encodeURIComponent(matchId)
                    : '#';
                $('#btnEditMatchPage').attr('href', editHref);
                $('#editMatchLinkWrapper').toggleClass('d-none', !isUpcoming);

                bootstrap.Modal.getOrCreateInstance('#matchDetailsModal').show();
            } else {
                AjaxHelper.notify((data && data.message) || 'Could not load match details.', false);
            }
        } catch (err) {
            const msg = (err && err.responseJSON && err.responseJSON.message) || 'Error fetching match details.';
            AjaxHelper.notify(msg, false);
        }
    });

    setApprovedTab($app.attr('data-initial-tab'));
});
