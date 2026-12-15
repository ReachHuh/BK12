$(function () {
    const $app = $('#approvalsPageApp');
    if (!$app.length) return;

    if (!window.AjaxHelper) {
        console.error('AjaxHelper is not defined before approvals-page.js.');
        return;
    }

    const $tabContent = $('#tabContent');
    const $templates = $('#mergedTabTemplates');
    const validTabs = ['clubs', 'stadiums', 'matches'];
    let activeReview = null;
    let ownerLoadSequence = 0;

    function normTab(t) {
        const c = String(t || '').toLowerCase().trim();
        return validTabs.includes(c) ? c : 'clubs';
    }

    function renderTab(tab) {
        const cleanTab = normTab(tab);

        $('#approvalsTabs .nav-link').each(function () {
            const btnTab = normTab($(this).attr('data-tab'));
            $(this).toggleClass('active', btnTab === cleanTab);
        });

        const $tpl = $templates.find('[data-tab-template="' + cleanTab + '"]');
        if ($tpl.length && $.trim($tpl.html()) !== '') {
            $tabContent.html($tpl.html());
        } else {
            $tabContent.html(
                '<div class="text-center py-5 text-muted">' +
                '<i class="bi bi-inbox fs-1 d-block mb-2"></i>' +
                '<p class="mb-0">There are no pending ' + cleanTab + ' requests to review.</p>' +
                '</div>'
            );
        }

        if (window.AdminTablePager) window.AdminTablePager.enhance($tabContent[0]);
    }

    $('#approvalsTabs').on('click', '.nav-link', function (e) {
        e.preventDefault();
        renderTab($(this).attr('data-tab'));
    });

    $(document).on('click', '.review-btn', function () {
        const $btn = $(this);
        activeReview = {
            id: parseInt($btn.attr('data-request-id'), 10),
            targetType: String($btn.attr('data-target-type') || 'club').toLowerCase(),
            actionUrl: String($btn.attr('data-action-url') || ''),
            requestIdAttr: $btn.attr('data-request-id'),
            requestType: String($btn.attr('data-request-type') || '')
        };

        $('#rejectedReasonInput').val('');
        $('#clubOwnerAssignment').addClass('d-none');
        $('#clubOwnerSelect').empty();
        $('#approveBtn').prop('disabled', false);
        bootstrap.Collapse.getOrCreateInstance('#rejectionSection', { toggle: false }).hide();
        $('#cancelRejectBtn').addClass('collapse');

        const isMatch = activeReview.targetType === 'match';
        $('#matchReviewContainer').toggleClass('d-none', !isMatch);
        $('#defaultReviewContainer').toggleClass('d-none', isMatch);

        if (isMatch) {
            $('#matchRequestedBy').text($btn.attr('data-username') || '-');
            $('#matchRequestedDate').text($btn.attr('data-requested-date') || '-');
            $('#matchDateText').text($btn.attr('data-match-date') || '-');
            $('#matchTimeText').text($btn.attr('data-match-time') || '-');
            $('#matchHomeName').text($btn.attr('data-home-name') || '-');
            $('#matchHomeLogo').attr('src', $btn.attr('data-home-logo') || '/images/default-club.png');
            $('#matchAwayName').text($btn.attr('data-away-name') || '-');
            $('#matchAwayLogo').attr('src', $btn.attr('data-away-logo') || '/images/default-club.png');
            $('#matchStadiumName').text($btn.attr('data-stadium-name') || '-');
            $('#matchStadiumLocation').text($btn.attr('data-stadium-location') || '-');
            $('#matchStadiumImg').attr('src', $btn.attr('data-stadium-img') || '/images/default-stadium.png');
            $('#matchNoteText').text($btn.attr('data-note') || '-');
        } else {
            const isStadium = activeReview.targetType === 'stadium';
            $('#modalEntityLabel').text(isStadium ? 'Stadium Name' : 'Club Name');
            $('#modalImageLabel').text(isStadium ? 'Stadium Image' : 'Club Logo');
            $('#modalRequestType').text($btn.attr('data-request-type') || '-');
            $('#modalRequestedBy').text($btn.attr('data-username') || '-');
            $('#modalClubName').text($btn.attr('data-name') || '-');
            $('#modalDate').text($btn.attr('data-date') || '-');
            $('#modalDescription').text($btn.attr('data-description') || 'No description provided.');
            $('#modalLogoImg').attr('src', $btn.attr('data-logo') || (isStadium ? '/images/default-stadium.png' : '/images/default-club.png'));
        }

        if (activeReview.targetType === 'club' && activeReview.requestType === 'NewClub') {
            loadEligibleClubOwners();
        }

        bootstrap.Modal.getOrCreateInstance('#reviewModal').show();
    });

    async function loadEligibleClubOwners() {
        const sequence = ++ownerLoadSequence;
        const url = $app.attr('data-eligible-club-owners-url');
        const $select = $('#clubOwnerSelect');
        $('#clubOwnerAssignment').removeClass('d-none');
        $select.prop('disabled', true).append($('<option>', {
            value: '', text: 'Loading eligible ClubOwners...'
        }));

        try {
            const response = await $.ajax({ url, method: 'GET', dataType: 'json' });
            if (sequence !== ownerLoadSequence) return;

            $select.empty();
            const owners = response && response.items ? response.items : [];
            if (!owners.length) {
                $select.append($('<option>', { value: '', text: 'No eligible ClubOwners found' }));
                $('#approveBtn').prop('disabled', true);
                return;
            }

            $select.append($('<option>', { value: '', text: 'Select a ClubOwner...' }));
            owners.forEach(owner => {
                const label = owner.email
                    ? `${owner.displayName} (${owner.email})`
                    : owner.displayName;
                $select.append($('<option>', { value: owner.id, text: label }));
            });
            $('#approveBtn').prop('disabled', false);
        } catch (err) {
            if (sequence !== ownerLoadSequence) return;
            $select.empty().append($('<option>', { value: '', text: 'Could not load ClubOwners' }));
            $('#approveBtn').prop('disabled', true);
            AjaxHelper.notify('Could not load eligible ClubOwners.', false);
        } finally {
            if (sequence === ownerLoadSequence) $select.prop('disabled', false);
        }
    }

    $('#rejectToggleBtn').on('click', function () {
        const $section = $('#rejectionSection');
        if (!$section.hasClass('show')) {
            bootstrap.Collapse.getOrCreateInstance('#rejectionSection', { toggle: false }).show();
            $('#cancelRejectBtn').removeClass('collapse');
            $('#rejectedReasonInput').trigger('focus');
            return;
        }
        submitStatus('Reject');
    });

    $('#cancelRejectBtn').on('click', function () {
        bootstrap.Collapse.getOrCreateInstance('#rejectionSection', { toggle: false }).hide();
        $('#cancelRejectBtn').addClass('collapse');
        $('#rejectedReasonInput').val('');
    });

    async function submitStatus(actionType) {
        if (!activeReview || !activeReview.actionUrl || !activeReview.id) return;

        const reason = $.trim($('#rejectedReasonInput').val());
        if (actionType === 'Reject' && !reason) {
            AjaxHelper.notify('Please enter a reason for rejection.', false);
            $('#rejectedReasonInput').trigger('focus');
            return;
        }

        const ownerUserId = activeReview.targetType === 'club' && activeReview.requestType === 'NewClub'
            ? $('#clubOwnerSelect').val()
            : null;
        if (actionType === 'Approve' && activeReview.targetType === 'club' &&
            activeReview.requestType === 'NewClub' && !ownerUserId) {
            AjaxHelper.notify('Select a ClubOwner before approving this club request.', false);
            return;
        }

        $('#approveBtn, #rejectToggleBtn').prop('disabled', true);
        try {
            const res = await AjaxHelper.postJson(activeReview.actionUrl, {
                id: activeReview.id,
                actionType: actionType,
                rejectedReason: actionType === 'Reject' ? reason : null,
                ownerUserId: ownerUserId
            }, { $scope: $app });

            if (res && res.success) {
                AjaxHelper.notify(res.message || 'Updated.', true);

                if (activeReview.requestIdAttr) {
                    $tabContent.find('tr[data-request-id="' + activeReview.requestIdAttr + '"]').remove();
                    $templates.find('tr[data-request-id="' + activeReview.requestIdAttr + '"]').remove();
                }
                if (window.AdminTablePager) window.AdminTablePager.refresh($tabContent[0]);

                bootstrap.Modal.getOrCreateInstance('#reviewModal')?.hide();
                activeReview = null;
            } else {
                AjaxHelper.notify((res && res.message) || 'Action failed.', false);
            }
        } catch (err) {
            const msg = (err && err.responseJSON && err.responseJSON.message) || 'Request failed.';
            AjaxHelper.notify(msg, false);
        } finally {
            $('#approveBtn, #rejectToggleBtn').prop('disabled', false);
        }
    }

    $('#approveBtn').on('click', () => submitStatus('Approve'));
    $('#rejectedReasonInput').on('keydown', function (e) {
        if (e.key === 'Enter' && !e.shiftKey) {
            e.preventDefault();
            submitStatus('Reject');
        }
    });

    renderTab($app.attr('data-initial-tab'));
});
