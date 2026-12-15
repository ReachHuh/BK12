$(function () {
    const $tabContent = $('#tabContent');
    if (!$tabContent.length) return;

    const $scope = $tabContent.closest('.container');
    const tabUrl = $tabContent.data('tabUrl');
    const validTabs = ['clubs', 'stadiums', 'matches'];

    let activeTab = normalizeTab($tabContent.data('initialTab'));
    let lastReviewBtn = null;
    let rejectionArmed = false;
    let tabRequestSeq = 0;

    function normalizeTab(tab) {
        const clean = String(tab || '').toLowerCase().trim();
        return validTabs.includes(clean) ? clean : 'clubs';
    }

    function syncUrlTab(tab) {
        const url = new URL(window.location.href);
        url.searchParams.set('tab', tab);
        history.replaceState(null, '', url.pathname + url.search);
    }

    function getLocalTemplateHtml(tab) {
        const $tpl = $('#mergedTabTemplates [data-tab-template="' + tab + '"]');
        return $tpl.length ? $tpl.html() : null;
    }

    $('#approvalsTabs .nav-link').off('click').on('click', function (e) {
        e.preventDefault();
        loadTab($(this).data('tab'));
    });

    async function loadTab(tab) {
        const targetTab = normalizeTab(tab);
        const seq = ++tabRequestSeq;
        activeTab = targetTab;

        $('#approvalsTabs .nav-link').each(function () {
            const isMatch = normalizeTab($(this).data('tab')) === targetTab;
            $(this).toggleClass('active', isMatch);
        });

        const localFallback = getLocalTemplateHtml(targetTab);
        if (!tabUrl && localFallback !== null) {
            $tabContent.html(localFallback);
            syncUrlTab(targetTab);
            return;
        }

        $tabContent.html(
            '<div class="text-center py-5 text-muted">' +
            '<div class="spinner-border" style="color:#E3A649;"></div>' +
            '<p class="mt-2 mb-0">Loading...</p></div>'
        );

        try {
            const html = await $.ajax({
                url: tabUrl,
                method: 'GET',
                data: { tab: targetTab },
                dataType: 'html'
            });

            if (seq !== tabRequestSeq) return;

            const $parsed = $('<div>').append($.parseHTML(html));
            const $matchedTemplate = $parsed.find('[data-tab-template="' + targetTab + '"]');

            if ($matchedTemplate.length) {
                $tabContent.html($matchedTemplate.html());
            } else if ($parsed.find('html, body, #approvalsTabs').length) {
                const fallback = getLocalTemplateHtml(targetTab);
                if (fallback !== null) {
                    $tabContent.html(fallback);
                } else {
                    throw new Error('Unexpected full-page response');
                }
            } else {
                $tabContent.html(html);
            }

            syncUrlTab(targetTab);
        } catch (e) {
            if (seq !== tabRequestSeq) return;

            const fallback = getLocalTemplateHtml(targetTab);
            if (fallback !== null) {
                $tabContent.html(fallback);
                syncUrlTab(targetTab);
                return;
            }

            $tabContent.html(
                '<div class="text-center py-5 text-muted">' +
                '<p class="mb-3">Failed to load requests.</p>' +
                '<button type="button" class="btn btn-amber btn-sm" onclick="location.reload()">Retry</button></div>'
            );
        }
    }

    loadTab(activeTab);

    $tabContent.off('click', '.review-btn').on('click', '.review-btn', function () {
        openReviewModal(this);
    });

    function openReviewModal(btn) {
        lastReviewBtn = btn;
        const d = $(btn).data();

        if (d.targetType === 'match') {
            $('#defaultReviewContainer').addClass('d-none');
            $('#matchReviewContainer').removeClass('d-none');

            $('#matchRequestedBy').text(d.username || 'System');
            $('#matchRequestedDate').text(d.requestedDate || '-');
            $('#matchDateText').text(d.matchDate || '-');
            $('#matchTimeText').text(d.matchTime || '-');
            $('#matchHomeName').text(d.homeName || '-');
            $('#matchHomeLogo').attr('src', d.homeLogo || '/images/default-club.png');
            $('#matchAwayName').text(d.awayName || '-');
            $('#matchAwayLogo').attr('src', d.awayLogo || '/images/default-club.png');
            $('#matchStadiumName').text(d.stadiumName || '-');
            $('#matchStadiumLocation').text(d.stadiumLocation || 'Phnom Penh, Cambodia');
            $('#matchStadiumImg').attr('src', d.stadiumImg || '/images/default-stadium.png');
            $('#matchNoteText').text(d.note || 'No additional notes provided.');
        } else {
            $('#matchReviewContainer').addClass('d-none');
            $('#defaultReviewContainer').removeClass('d-none');

            const isStadium = d.targetType === 'stadium';
            $('#modalEntityLabel').text(isStadium ? 'Stadium Name' : 'Club Name');
            $('#modalImageLabel').text(isStadium ? 'Stadium Image' : 'Club Logo');

            $('#modalClubName').text(d.name);
            $('#modalRequestedBy').text(d.username);
            $('#modalDate').text(d.date);
            $('#modalDescription').text(d.description || 'No description provided.');

            const $typeEl = $('#modalRequestType');
            const reqType = d.requestType;
            $typeEl.removeClass('text-primary text-info text-warning');
            if (reqType === 'ClaimClub') {
                $typeEl.text('Claim Existing Club').addClass('text-info');
            } else if (reqType === 'EditClub' || reqType === 'EditStadium') {
                $typeEl.text(isStadium ? 'Edit Stadium Information' : 'Edit Club Information').addClass('text-warning');
            } else {
                $typeEl.text('New Request').addClass('text-primary');
            }

            let imgUrl = d.logo;
            if (imgUrl && String(imgUrl).trim() !== '' && imgUrl !== 'null') {
                imgUrl = String(imgUrl);
                if (!imgUrl.startsWith('http') && !imgUrl.startsWith('/')) imgUrl = '/' + imgUrl;
            } else {
                imgUrl = isStadium ? '/images/default-stadium.png' : '/images/default-club.png';
            }
            $('#modalLogoImg').attr('src', imgUrl);
        }

        resetRejectionMode();
        bootstrap.Modal.getOrCreateInstance($('#reviewModal')[0]).show();
    }

    const $rejectToggleBtn = $('#rejectToggleBtn');
    const $cancelRejectBtn = $('#cancelRejectBtn');
    const $rejectionSection = $('#rejectionSection');
    const $rejectedReasonInput = $('#rejectedReasonInput');

    $rejectToggleBtn.off('click').on('click', function () {
        if (!rejectionArmed) {
            rejectionArmed = true;
            bootstrap.Collapse.getOrCreateInstance($rejectionSection[0]).show();
            bootstrap.Collapse.getOrCreateInstance($cancelRejectBtn[0]).show();
            $rejectToggleBtn
                .text('Confirm Rejection')
                .removeClass('btn-danger')
                .addClass('btn-warning');
            setTimeout(() => $rejectedReasonInput.trigger('focus'), 150);
        } else {
            const reason = $.trim($rejectedReasonInput.val());
            if (!reason) {
                showToast('Please provide a rejection reason.', false);
                $rejectedReasonInput.trigger('focus');
                return;
            }
            if (confirm('Are you sure you want to reject this request?')) {
                submitReview('Reject', reason);
            }
        }
    });

    $cancelRejectBtn.off('click').on('click', resetRejectionMode);

    $('#approveBtn').off('click').on('click', function () {
        if (confirm('Are you sure you want to approve this request?')) {
            submitReview('Approve', '');
        }
    });

    function resetRejectionMode() {
        rejectionArmed = false;
        bootstrap.Collapse.getOrCreateInstance($rejectionSection[0]).hide();
        bootstrap.Collapse.getOrCreateInstance($cancelRejectBtn[0]).hide();
        $rejectToggleBtn
            .text('Reject')
            .removeClass('btn-warning')
            .addClass('btn-danger');
        $rejectedReasonInput.val('');
    }

    async function submitReview(actionType, reason) {
        if (!lastReviewBtn) return;

        const $btn = $(lastReviewBtn);
        const actionUrl = $btn.data('actionUrl');
        const requestId = parseInt($btn.data('requestId'), 10);

        if (!actionUrl || !requestId) {
            showToast('Missing request action metadata.', false);
            return;
        }

        if (!window.AjaxHelper || typeof window.AjaxHelper.postJson !== 'function') {
            showToast('AjaxHelper.postJson is not available.', false);
            return;
        }

        let data;
        try {
            data = await window.AjaxHelper.postJson(actionUrl, {
                id: requestId,
                actionType: actionType,
                rejectedReason: actionType === 'Reject' ? reason : null
            }, { $scope: $scope });
        } catch (err) {
            const msg = (err && err.responseJSON && err.responseJSON.message) || 'Network error. Please try again.';
            showToast(msg, false);
            return;
        }

        showToast((data && data.message) || 'Action completed.', Boolean(data && data.success));

        if (data && data.success) {
            bootstrap.Modal.getOrCreateInstance($('#reviewModal')[0]).hide();
            removeRequestRow(requestId);
        }
    }

    function removeRequestRow(requestId) {
        const $row = $tabContent.find('tr[data-request-id="' + requestId + '"]');
        if (!$row.length) return;

        const $tbody = $row.parent();
        $row.remove();

        if ($tbody.children().length === 0) {
            const $tableWrap = $tbody.closest('.table-responsive');
            if ($tableWrap.length) $tableWrap.addClass('d-none');
            const $empty = $tabContent.find('.empty-state, #emptyState').first();
            if ($empty.length) $empty.removeClass('d-none');
        }
    }

    function showToast(message, success) {
        const $container = $('#toastContainer');
        const $toast = $('<div>', {
            class: 'approvals-toast ' + (success ? 'toast-success' : 'toast-error'),
            text: message
        });
        $container.append($toast);
        setTimeout(() => $toast.remove(), 4000);
    }
});
