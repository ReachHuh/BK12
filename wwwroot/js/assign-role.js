(function ($) {
    'use strict';

    $(function () {
        const $app = $('#assignRoleApp');
        if (!$app.length || !window.AjaxHelper) return;

        if (window.AdminTablePager) window.AdminTablePager.enhance($app[0]);

        const assignUrl = $app.data('assignUrl');
        const $confirmModal = $('#confirmRoleModal');
        let $pendingButton = $();

        function setBusy($button, busy) {
            $button.prop('disabled', busy);
            if (busy) {
                $button.data('label', $button.text());
                $button.text('…');
            } else {
                $button.text($button.data('label') || $button.text());
            }
        }

        function escapeHtml(value) {
            return $('<div>').text(value == null ? '' : String(value)).html();
        }

        function renderBadges(roles) {
            const badgeClasses = {
                admin: 'role-admin',
                staff: 'role-staff',
                clubowner: 'role-clubowner',
                user: 'role-user'
            };

            return roles.map(role => {
                const badgeClass = badgeClasses[String(role).toLowerCase()] || 'role-user';
                return `<span class="role-badge ${badgeClass} me-1">${escapeHtml(role)}</span>`;
            }).join('');
        }

        function refreshRow($row, roles) {
            $row.attr('data-roles', JSON.stringify(roles));
            $row.find('.role-badges').html(renderBadges(roles));

            $row.find('.role-toggle-btn').each(function () {
                const $button = $(this);
                const hasRole = roles.some(role => role.toLowerCase() === String($button.attr('data-role')).toLowerCase());
                $button.attr('data-assign', hasRole ? 'false' : 'true')
                    .toggleClass('unassign', hasRole)
                    .toggleClass('assign', !hasRole)
                    .text(hasRole ? 'Remove' : 'Assign');
            });
        }

        function showConfirmation($button) {
            $pendingButton = $button;
            const assign = String($button.attr('data-assign')) === 'true';
            const role = $button.attr('data-role') || '';
            const username = $button.attr('data-username') || '';
            const verb = assign ? 'assign' : 'unassign';
            const $roleBadge = $('<span>', { class: 'role-badge role-admin', text: role });
            const $body = $('#confirmBody').empty();

            $body.append(
                `You are about to ${verb} the role `,
                $roleBadge,
                ` ${assign ? 'to' : 'from'} user `,
                $('<strong>').text(username),
                '.'
            );
            $('#confirmBtn').text(assign ? 'Yes, assign role' : 'Yes, remove role');
            bootstrap.Modal.getOrCreateInstance($confirmModal[0]).show();
        }

        function updateRoleRow(data) {
            const $row = $('tr[data-user-row]').filter(function () {
                return $(this).attr('data-user-row') === String(data.userId);
            }).first();
            if (!$row.length) return;

            let roles = [];
            try {
                roles = JSON.parse($row.attr('data-roles') || '[]');
            } catch (error) {
                roles = [];
            }

            roles = data.assign
                ? [...new Set([...roles, data.roleName])]
                : roles.filter(role => role.toLowerCase() !== String(data.roleName).toLowerCase());
            refreshRow($row, roles);

            if (window.AdminTablePager) {
                window.AdminTablePager.refresh($row.closest('.admin-table-paging')[0]);
            }
        }

        async function submitRoleChange() {
            if (!$pendingButton.length || !assignUrl) return;

            const $button = $pendingButton;
            const assign = String($button.attr('data-assign')) === 'true';
            bootstrap.Modal.getInstance($confirmModal[0])?.hide();
            setBusy($button, true);
            let response = null;

            try {
                response = await AjaxHelper.postJson(assignUrl, {
                    userId: $button.attr('data-userid'),
                    roleName: $button.attr('data-role'),
                    assign
                }, { $scope: $app });

                AjaxHelper.notify(response.message || 'Role updated.', Boolean(response.success));
            } catch (error) {
                const message = error?.responseJSON?.message || 'Network error. Please try again.';
                AjaxHelper.notify(message, false);
            } finally {
                setBusy($button, false);
                $pendingButton = $();
            }

            if (response && response.success) updateRoleRow(response);
        }

        $(document).on('click', '.role-toggle-btn', function () {
            showConfirmation($(this));
        });
        $('#confirmBtn').on('click', submitRoleChange);
    });
})(jQuery);
