(function ($) {
    'use strict';

    const defaultPageSize = 10;
    const tableSelector = 'table[data-admin-pagination]';

    function createElement(tag, className, text) {
        return $('<' + tag + '>')
            .addClass(className || '')
            .text(text == null ? '' : text);
    }

    function createToolbar() {
        const $toolbar = createElement('div', 'admin-table-pager-toolbar');
        const $searchWrap = createElement('label', 'admin-table-pager-search');
        const $searchIcon = createElement('i', 'bi bi-search').attr('aria-hidden', 'true');
        const $search = createElement('input', 'form-control')
            .attr({ type: 'search', placeholder: 'Filter this list…', 'aria-label': 'Filter table rows' })
            .attr('data-admin-table-search', 'true');
        $searchWrap.append($searchIcon, $search);

        const $sizeLabel = createElement('label', 'admin-table-pager-size').append('Rows per page');
        const $size = createElement('select', 'form-select form-select-sm')
            .attr({ 'aria-label': 'Rows per page', 'data-admin-table-page-size': 'true' });
        [10, 25, 50].forEach(value => {
            $size.append($('<option>').val(value).text(value).prop('selected', value === defaultPageSize));
        });
        $sizeLabel.append($size);
        $toolbar.append($searchWrap, $sizeLabel);
        return $toolbar;
    }

    function createFooter() {
        const $footer = createElement('div', 'admin-table-pager-footer');
        const $count = createElement('span', 'admin-table-pager-count').attr('data-admin-table-count', 'true');
        const $pager = createElement('nav', 'admin-table-pager-buttons')
            .attr({ 'aria-label': 'Table pages', 'data-admin-table-pager-buttons': 'true' });
        return $footer.append($count, $pager);
    }

    function prepareTable(table) {
        const $table = $(table);
        if (!$table.length || $table.data('adminPagerReady')) return;

        const $responsive = $table.closest('.table-responsive').length
            ? $table.closest('.table-responsive')
            : $table;
        let $wrapper = $table.closest('.admin-table-paging');
        if (!$wrapper.length) {
            $wrapper = createElement('section', 'admin-table-paging');
            $responsive.before($wrapper);
            $wrapper.append($responsive);
        }

        if (!$wrapper.children('.admin-table-pager-toolbar').length) {
            $wrapper.prepend(createToolbar());
        }
        if (!$wrapper.children('.admin-table-pager-footer').length) {
            $wrapper.append(createFooter());
        }

        const $body = $table.find('tbody').first();
        if (!$body.length) return;

        $body.children('tr').filter(function () {
            return $(this).children('td[colspan]').length > 0;
        }).remove();

        const columnCount = $table.find('thead tr').first().children('th,td').length || 1;
        const $emptyRow = $('<tr>', { class: 'admin-table-pager-empty' })
            .append($('<td>').attr('colspan', columnCount).addClass('text-center py-4 text-muted'));
        $table.data('adminPager', {
            page: 1,
            pageSize: defaultPageSize,
            query: '',
            $emptyRow
        });
        $table.data('adminPagerReady', true);
        render($table);
    }

    function addPageButton($pager, label, page, disabled, active, ariaLabel) {
        const $button = createElement('button', 'admin-table-page-btn' + (active ? ' active' : ''), label)
            .attr({ type: 'button', 'data-page': page, 'aria-label': ariaLabel || `Page ${label}` })
            .prop('disabled', disabled);
        if (active) $button.attr('aria-current', 'page');
        $pager.append($button);
    }

    function renderPagination($pager, page, totalPages) {
        $pager.empty();
        addPageButton($pager, '‹', Math.max(1, page - 1), page === 1, false, 'Previous page');

        let start = Math.max(1, page - 2);
        let end = Math.min(totalPages, start + 4);
        start = Math.max(1, end - 4);
        if (start > 1) {
            addPageButton($pager, '1', 1, false, false);
            if (start > 2) $pager.append(createElement('span', 'admin-table-page-ellipsis', '…'));
        }

        for (let number = start; number <= end; number++) {
            addPageButton($pager, String(number), number, false, number === page);
        }

        if (end < totalPages) {
            if (end < totalPages - 1) $pager.append(createElement('span', 'admin-table-page-ellipsis', '…'));
            addPageButton($pager, String(totalPages), totalPages, false, false);
        }

        addPageButton($pager, '›', Math.min(totalPages, page + 1), page === totalPages, false, 'Next page');
    }

    function render(table) {
        const $table = $(table);
        const state = $table.data('adminPager');
        if (!state) return;

        const $body = $table.find('tbody').first();
        const $wrapper = $table.closest('.admin-table-paging');
        const $rows = $body.children('tr').not(state.$emptyRow);
        state.$emptyRow.detach();

        const matches = $rows.filter(function () {
            return !state.query || $(this).text().toLowerCase().includes(state.query);
        }).toArray();
        const totalPages = Math.max(1, Math.ceil(matches.length / state.pageSize));
        state.page = Math.min(state.page, totalPages);
        const first = (state.page - 1) * state.pageSize;

        $rows.prop('hidden', true);
        $(matches.slice(first, first + state.pageSize)).prop('hidden', false);
        if (!matches.length) {
            state.$emptyRow.find('td').text(state.query ? 'No matching records found.' : 'No records available.');
            $body.append(state.$emptyRow);
        }

        const rangeEnd = Math.min(first + state.pageSize, matches.length);
        $wrapper.find('[data-admin-table-count]').text(matches.length
            ? `Showing ${first + 1}–${rangeEnd} of ${matches.length}`
            : 'No matching records');

        renderPagination($wrapper.find('[data-admin-table-pager-buttons]'), state.page, totalPages);
        const $search = $wrapper.find('[data-admin-table-search]');
        if ($search.val() !== state.query) $search.val(state.query);
        $wrapper.find('[data-admin-table-page-size]').val(String(state.pageSize));
    }

    function findTable(element) {
        return $(element).closest('.admin-table-paging').find(tableSelector).first();
    }

    $(document)
        .on('input.adminTablePager', '[data-admin-table-search]', function () {
            const $table = findTable(this);
            const state = $table.data('adminPager');
            if (!state) return;
            state.query = $.trim($(this).val() || '').toLowerCase();
            state.page = 1;
            render($table);
        })
        .on('change.adminTablePager', '[data-admin-table-page-size]', function () {
            const $table = findTable(this);
            const state = $table.data('adminPager');
            if (!state) return;
            state.pageSize = Number($(this).val()) || defaultPageSize;
            state.page = 1;
            render($table);
        })
        .on('click.adminTablePager', '[data-admin-table-pager-buttons] [data-page]', function () {
            if ($(this).prop('disabled')) return;
            const $table = findTable(this);
            const state = $table.data('adminPager');
            if (!state) return;
            state.page = Number($(this).attr('data-page')) || 1;
            render($table);
        });

    window.AdminTablePager = {
        enhance(root) {
            const $root = $(root);
            $root.filter(tableSelector).add($root.find(tableSelector)).each(function () {
                prepareTable(this);
            });
        },
        refresh(root) {
            const $root = $(root);
            $root.filter(tableSelector).add($root.find(tableSelector)).each(function () {
                if (!$(this).data('adminPagerReady')) prepareTable(this);
                else render(this);
            });
        }
    };
})(jQuery);
