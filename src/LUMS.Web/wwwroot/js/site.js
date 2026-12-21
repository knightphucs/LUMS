(function () {
    'use strict';

    function toast(message, kind) {
        var region = document.getElementById('toast-region');
        if (!region) { return; }
        var el = document.createElement('div');
        el.className = 'toast' + (kind ? ' toast--' + kind : '');
        el.textContent = message;
        region.appendChild(el);
        window.setTimeout(function () { el.remove(); }, 4500);
    }

    document.addEventListener('click', function (e) {
        var target = e.target.closest('[data-toast]');
        if (!target) { return; }
        e.preventDefault();
        toast(target.getAttribute('data-toast'));
    });

    function csrfToken() {
        var match = document.cookie.match(/(?:^|;\s*)XSRF-TOKEN=([^;]+)/);
        return match ? decodeURIComponent(match[1]) : '';
    }

    function formatDate(iso) {
        var p = String(iso).split('-');
        return p.length === 3 ? p[2] + '/' + p[1] + '/' + p[0] : iso;
    }

    document.addEventListener('click', function (e) {
        var button = e.target.closest('[data-renew]');
        if (!button) { return; }

        var loanId = button.getAttribute('data-renew');
        var row = button.closest('[data-loan-row]');
        button.classList.add('is-loading');

        fetch('/api/loans/' + encodeURIComponent(loanId) + '/renew', {
            method: 'POST',
            headers: { 'X-CSRF-TOKEN': csrfToken(), 'Accept': 'application/json' },
            credentials: 'same-origin'
        })
            .then(function (res) {
                return res.json().catch(function () { return {}; }).then(function (body) {
                    return { ok: res.ok, status: res.status, body: body };
                });
            })
            .then(function (r) {
                if (r.ok) {
                    var due = row && row.querySelector('[data-due]');
                    if (due) { due.textContent = formatDate(r.body.newDueDate); due.classList.remove('text-danger'); }
                    toast('Gia hạn thành công. Hạn trả mới: ' + formatDate(r.body.newDueDate), 'ok');
                    window.setTimeout(function () { window.location.reload(); }, 1200);
                    return;
                }

                button.classList.remove('is-loading');
                if (r.status === 401) {
                    window.location.href = '/Account/Login?returnUrl=' + encodeURIComponent(window.location.pathname);
                    return;
                }
                toast(r.body.detail || r.body.title || 'Không thể gia hạn. Vui lòng thử lại.', 'error');
            })
            .catch(function () {
                button.classList.remove('is-loading');
                toast('Không kết nối được máy chủ. Vui lòng thử lại.', 'error');
            });
    });

    document.querySelectorAll('[data-tabs]').forEach(function (root) {
        var tabs = Array.prototype.slice.call(root.querySelectorAll('[role="tab"]'));

        function select(tab) {
            tabs.forEach(function (t) {
                var active = t === tab;
                t.classList.toggle('is-active', active);
                t.setAttribute('aria-selected', active ? 'true' : 'false');
                t.tabIndex = active ? 0 : -1;
                var panel = document.getElementById(t.getAttribute('aria-controls'));
                if (panel) { panel.hidden = !active; }
            });
        }

        tabs.forEach(function (tab, i) {
            tab.addEventListener('click', function () { select(tab); });
            tab.addEventListener('keydown', function (e) {
                var next = e.key === 'ArrowRight' ? tabs[(i + 1) % tabs.length]
                    : e.key === 'ArrowLeft' ? tabs[(i - 1 + tabs.length) % tabs.length] : null;
                if (next) { e.preventDefault(); select(next); next.focus(); }
            });
        });
    });

    document.querySelectorAll('[data-toggle-password]').forEach(function (btn) {
        btn.addEventListener('click', function () {
            var input = btn.closest('.field__password').querySelector('input');
            var show = input.type === 'password';
            input.type = show ? 'text' : 'password';
            btn.textContent = show ? 'Ẩn' : 'Hiện';
        });
    });

    document.querySelectorAll('select[data-autosubmit]').forEach(function (select) {
        select.addEventListener('change', function () { select.form.submit(); });
    });

    document.querySelectorAll('[data-open-dialog]').forEach(function (btn) {
        btn.addEventListener('click', function () {
            var dialog = document.getElementById(btn.getAttribute('data-open-dialog'));
            if (dialog && typeof dialog.showModal === 'function') { dialog.showModal(); }
        });
    });
    document.querySelectorAll('[data-close-dialog]').forEach(function (btn) {
        btn.addEventListener('click', function () { btn.closest('dialog').close(); });
    });
    // Form cần xác nhận trước khi gửi (vd hủy đặt trước — FR-01-05).
    document.querySelectorAll('form[data-confirm]').forEach(function (form) {
        form.addEventListener('submit', function (e) {
            if (!window.confirm(form.getAttribute('data-confirm'))) { e.preventDefault(); }
        });
    });
    document.querySelectorAll('form[data-toast-on-submit]').forEach(function (form) {
        form.addEventListener('submit', function () { toast(form.getAttribute('data-toast-on-submit')); });
    });

    // Hộp thoại Thêm/Sửa sách (Staff/Books): cùng một form, đổi tiêu đề + action theo chế độ.
    var bookDialog = document.getElementById('book-dialog');
    if (bookDialog) {
        var bookForm = bookDialog.querySelector('form');
        var bookFields = ['Title', 'Author', 'Category', 'Isbn', 'ShelfLocation'];

        var setBookMode = function (edit) {
            document.getElementById('book-dialog-title').textContent = edit ? 'Sửa thông tin sách' : 'Thêm sách mới';
            bookForm.action = bookForm.getAttribute(edit ? 'data-update-action' : 'data-create-action');
            var copies = bookForm.elements.CopyCount;
            copies.disabled = edit;
            copies.closest('[data-create-only]').hidden = edit;
        };

        var coverPreview = bookDialog.querySelector('[data-cover-preview]');
        var coverInput = bookDialog.querySelector('[data-cover-input]');
        var coverRemove = bookDialog.querySelector('[data-cover-remove]');
        var currentCover = '';
        var objectUrl = null;

        // Ảnh xem trước: file vừa chọn > ảnh bìa hiện tại (khi sửa, chưa tích "Gỡ") > ẩn.
        var showCover = function () {
            if (objectUrl) { URL.revokeObjectURL(objectUrl); objectUrl = null; }
            var file = coverInput.files && coverInput.files[0];
            var removing = coverRemove.querySelector('input').checked;
            var src = file ? (objectUrl = URL.createObjectURL(file)) : (removing ? '' : currentCover);
            coverPreview.hidden = !src;
            if (src) { coverPreview.src = src; } else { coverPreview.removeAttribute('src'); }
        };
        coverInput.addEventListener('change', showCover);
        coverRemove.querySelector('input').addEventListener('change', showCover);

        var resetBookForm = function () {
            bookDialog.querySelectorAll('.field__error').forEach(function (el) { el.textContent = ''; });
            var formError = bookDialog.querySelector('[data-form-error]');
            formError.textContent = '';
            formError.hidden = true;
            bookForm.reset();
            bookFields.concat(['id', 'CopyCount']).forEach(function (name) { bookForm.elements[name].value = ''; });
            currentCover = '';
            coverRemove.hidden = true;
            showCover();
        };

        document.addEventListener('click', function (e) {
            var create = e.target.closest('[data-create-book]');
            var edit = e.target.closest('[data-edit-book]');
            if (!create && !edit) { return; }

            resetBookForm();
            setBookMode(!!edit);
            if (edit) {
                var values = [edit.dataset.title, edit.dataset.author, edit.dataset.category, edit.dataset.isbn, edit.dataset.shelf];
                bookFields.forEach(function (name, i) { bookForm.elements[name].value = values[i] || ''; });
                bookForm.elements.id.value = edit.getAttribute('data-edit-book');
                currentCover = edit.dataset.cover || '';
                coverRemove.hidden = !currentCover;
                showCover();
            }
            if (typeof bookDialog.showModal === 'function') { bookDialog.showModal(); }
        });
    }

    // Hủy ở hộp gộp ISBN: mở lại form Thêm sách (vẫn giữ dữ liệu đã nhập).
    document.querySelectorAll('[data-reopen-dialog]').forEach(function (btn) {
        btn.addEventListener('click', function () {
            var dialog = document.getElementById(btn.getAttribute('data-reopen-dialog'));
            if (dialog && typeof dialog.showModal === 'function') { dialog.showModal(); }
        });
    });

    // Quầy Mượn/Trả: Enter trong ô quét (máy quét mã vạch gửi Enter) bấm đúng nút của ô đó thay vì nút đầu form.
    document.querySelectorAll('[data-enter-submit]').forEach(function (input) {
        input.addEventListener('keydown', function (e) {
            if (e.key !== 'Enter' || !input.form) { return; }
            var button = document.getElementById(input.getAttribute('data-enter-submit'));
            if (!button) { return; }
            e.preventDefault();
            if (typeof input.form.requestSubmit === 'function') { input.form.requestSubmit(button); } else { button.click(); }
        });
    });

    // Quét lỗi thì ô vẫn giữ mã cũ: bôi đen sẵn để lần quét tiếp theo ghi đè, không bị nối vào sau.
    var scanField = document.querySelector('[data-enter-submit][autofocus]');
    if (scanField && scanField.value) { scanField.select(); }

    // Ô chọn ảnh: báo "Ảnh tối đa 2 MB." ngay khi chọn file quá lớn và chặn gửi form (server vẫn kiểm tra lại).
    document.querySelectorAll('input[type="file"][data-max-bytes]').forEach(function (input) {
        input.addEventListener('change', function () {
            var file = input.files && input.files[0];
            var tooBig = !!file && file.size > Number(input.getAttribute('data-max-bytes'));
            input.setCustomValidity(tooBig ? 'Ảnh tối đa 2 MB.' : '');
            if (tooBig) { input.reportValidity(); }
        });
    });

    // Phạt & Hỏng/Mất (FR-02-04): đổi loại sự cố → điền phí mặc định theo Quy định,
    // trừ khi Thủ thư đã tự sửa số tiền (khác phí mặc định của loại đang chọn).
    document.querySelectorAll('form[data-incident-form]').forEach(function (form) {
        var amount = form.querySelector('[data-incident-amount]');
        var fees = { Hong: form.getAttribute('data-damage-fee'), Mat: form.getAttribute('data-loss-fee') };
        var current = form.querySelector('input[name="Type"]:checked');
        var lastDefault = current ? fees[current.value] : null;
        form.querySelectorAll('input[name="Type"]').forEach(function (radio) {
            radio.addEventListener('change', function () {
                if (amount.value === '' || amount.value === lastDefault) { amount.value = fees[radio.value]; }
                lastDefault = fees[radio.value];
            });
        });
    });

    // Dòng bảng có data-href: bấm vào bất kỳ chỗ nào của dòng đều chuyển trang (Dashboard → trang chi tiết).
    // Liên kết/nút bên trong dòng vẫn tự xử lý, không bị chặn.
    document.addEventListener('click', function (e) {
        var row = e.target.closest('tr[data-href]');
        if (!row || e.target.closest('a, button, input, select, textarea, label')) { return; }
        window.location.href = row.getAttribute('data-href');
    });

    // FR-03-01: Account Management uses Phuc's REST API; do not duplicate business rules in the browser.
    var accountRoot = document.querySelector('[data-account-management]');
    if (accountRoot) {
        var accountDialog = document.getElementById('account-dialog');
        var accountForm = accountDialog && accountDialog.querySelector('[data-account-form]');
        var accountRows = accountRoot.querySelector('[data-account-rows]');
        var accountCount = accountRoot.querySelector('[data-account-count]');
        var accountKeyword = accountRoot.querySelector('[data-account-keyword]');
        var accountRole = accountRoot.querySelector('[data-account-role]');
        var accountStatus = accountRoot.querySelector('[data-account-status]');
        var accountItems = [];
        var accountFiltered = [];
        var accountPage = 1;
        var accountPageSize = 10;
        var currentAdminId = Number(accountRoot.getAttribute('data-current-account-id'));
        var accountBusy = false;

        accountRole.value = accountRoot.getAttribute('data-initial-role') || '';
        accountStatus.value = accountRoot.getAttribute('data-initial-status') || '';

        function accountRoleName(value) {
            return value === 'Admin' ? 'Admin' : value === 'ThuThu' ? 'Thủ thư' : 'Độc giả';
        }
        function accountStatusName(value) {
            return value === 'ChoXacNhan' ? 'Chờ xác nhận' : value === 'Khoa' ? 'Đã khóa' : 'Hoạt động';
        }
        function accountStatusClass(value) {
            return value === 'ChoXacNhan' ? 'badge--warn' : value === 'Khoa' ? 'badge--danger' : 'badge--ok';
        }
        function accountToast(message, kind) { toast(message, kind || 'ok'); }
        function accountErrorMessage(body) {
            return body.detail || body.title || 'Không thể thực hiện thao tác. Vui lòng thử lại.';
        }
        async function accountRequest(url, options) {
            options = options || {};
            options.credentials = 'same-origin';
            options.headers = Object.assign({ 'Accept': 'application/json' }, options.headers || {});
            if (options.method && options.method !== 'GET') {
                options.headers['Content-Type'] = 'application/json';
                options.headers['X-CSRF-TOKEN'] = csrfToken();
            }
            var response = await fetch(url, options);
            var body = await response.json().catch(function () { return {}; });
            if (response.status === 401) {
                window.location.href = '/Account/Login?returnUrl=' + encodeURIComponent(window.location.pathname);
                throw new Error('Phiên đăng nhập đã hết hạn.');
            }
            if (!response.ok) {
                var error = new Error(accountErrorMessage(body));
                error.status = response.status;
                error.body = body;
                throw error;
            }
            return body;
        }
        async function loadAccounts() {
            if (accountBusy) { return; }
            accountBusy = true;
            accountRows.innerHTML = '<tr><td colspan="6" class="muted center">Đang tải tài khoản...</td></tr>';
            try {
                var query = new URLSearchParams({ page: '1', pageSize: '100' });
                if (accountRole.value) { query.set('role', accountRole.value); }
                if (accountStatus.value) { query.set('status', accountStatus.value); }
                var first = await accountRequest('/api/admin/accounts?' + query.toString());
                accountItems = (first.items || []).slice();
                var pages = Number(first.totalPages || 1);
                for (var page = 2; page <= pages; page++) {
                    query.set('page', String(page));
                    var next = await accountRequest('/api/admin/accounts?' + query.toString());
                    accountItems = accountItems.concat(next.items || []);
                }
                applyAccountSearch();
            } catch (error) {
                accountRows.innerHTML = '<tr><td colspan="6" class="muted center">Không tải được danh sách tài khoản.</td></tr>';
                accountCount.textContent = error.message;
                accountToast(error.message, 'error');
            } finally {
                accountBusy = false;
            }
        }
        function applyAccountSearch() {
            var keyword = accountKeyword.value.trim().toLocaleLowerCase('vi');
            accountFiltered = accountItems.filter(function (item) {
                return !keyword || [item.fullName, item.code, item.email].some(function (value) {
                    return String(value || '').toLocaleLowerCase('vi').includes(keyword);
                });
            });
            accountPage = 1;
            renderAccountRows();
        }
        function makeCell(row, text, className) {
            var cell = document.createElement('td');
            cell.textContent = text == null ? '' : String(text);
            if (className) { cell.className = className; }
            row.appendChild(cell);
            return cell;
        }
        function makeAction(label, action, id, className, confirmText) {
            var button = document.createElement('button');
            button.type = 'button';
            button.className = className || 'btn btn--outline-muted btn--sm';
            button.textContent = label;
            button.setAttribute('data-account-action', action);
            button.setAttribute('data-account-id', String(id));
            if (confirmText) { button.setAttribute('data-account-confirm', confirmText); }
            return button;
        }
        function renderAccountRows() {
            accountRows.replaceChildren();
            var total = accountFiltered.length;
            var pages = Math.max(1, Math.ceil(total / accountPageSize));
            accountPage = Math.min(accountPage, pages);
            var start = (accountPage - 1) * accountPageSize;
            var visible = accountFiltered.slice(start, start + accountPageSize);
            accountCount.textContent = 'Tìm thấy ' + total + ' tài khoản';
            accountRoot.querySelector('[data-account-page]').textContent = 'Trang ' + accountPage + ' / ' + pages;
            accountRoot.querySelector('[data-account-page-label]').textContent = total ? ('Hiển thị ' + (start + 1) + '–' + Math.min(start + visible.length, total)) : '';
            accountRoot.querySelector('[data-account-prev]').disabled = accountPage <= 1;
            accountRoot.querySelector('[data-account-next]').disabled = accountPage >= pages;
            if (!visible.length) {
                var empty = document.createElement('tr');
                var emptyCell = document.createElement('td');
                emptyCell.colSpan = 6; emptyCell.className = 'muted center'; emptyCell.textContent = 'Không có tài khoản phù hợp.';
                empty.appendChild(emptyCell); accountRows.appendChild(empty); return;
            }
            visible.forEach(function (item) {
                var tr = document.createElement('tr');
                // Bấm vào dòng (ngoài các nút) → trang thông tin + nhật ký của tài khoản (xử lý chung ở tr[data-href]).
                tr.setAttribute('data-href', '/Admin/AccountDetails/' + encodeURIComponent(item.id));
                makeCell(tr, item.code, 'nowrap');
                makeCell(tr, item.fullName);
                makeCell(tr, item.email);
                var roleCell = makeCell(tr, '');
                var roleBadge = document.createElement('span'); roleBadge.className = 'badge ' + (item.role === 'Admin' ? 'badge--danger' : item.role === 'ThuThu' ? 'badge--ok' : 'badge--neutral');
                roleBadge.textContent = accountRoleName(item.role); roleCell.appendChild(roleBadge);
                var statusCell = makeCell(tr, '');
                var statusBadge = document.createElement('span'); statusBadge.className = 'badge ' + accountStatusClass(item.status);
                statusBadge.textContent = accountStatusName(item.status); statusCell.appendChild(statusBadge);
                var actions = makeCell(tr, '', 'row-actions account-row-actions');
                actions.appendChild(makeAction('Sửa', 'edit', item.id, 'btn btn--outline-muted btn--sm'));
                if (item.status === 'ChoXacNhan') {
                    actions.appendChild(makeAction('Duyệt', 'approve', item.id, 'btn btn--outline btn--sm', 'Duyệt tài khoản ' + item.fullName + '?'));
                } else if (item.status === 'HoatDong' && item.id !== currentAdminId) {
                    actions.appendChild(makeAction('Khóa', 'lock', item.id, 'btn btn--outline-danger btn--sm', 'Khóa tài khoản ' + item.fullName + '?'));
                } else if (item.status === 'Khoa') {
                    actions.appendChild(makeAction('Mở khóa', 'unlock', item.id, 'btn btn--outline btn--sm', 'Mở khóa tài khoản ' + item.fullName + '?'));
                }
                accountRows.appendChild(tr);
            });
        }
        function clearAccountErrors() {
            accountForm.querySelectorAll('[data-error-for]').forEach(function (el) { el.textContent = ''; });
            accountForm.querySelectorAll('.is-invalid').forEach(function (el) { el.classList.remove('is-invalid'); });
            var summary = accountForm.querySelector('[data-account-form-error]');
            summary.hidden = true; summary.textContent = '';
        }
        function setAccountError(key, message) {
            var target = accountForm.querySelector('[data-error-for="' + key + '"]');
            var input = accountForm.elements.namedItem(key);
            if (target) { target.textContent = message; }
            if (input && input.classList) { input.classList.add('is-invalid'); }
        }
        function openAccountDialog(item) {
            clearAccountErrors();
            accountForm.reset();
            var editing = !!item;
            accountForm.dataset.editId = editing ? String(item.id) : '';
            document.getElementById('account-dialog-title').textContent = editing ? 'Sửa tài khoản' : 'Tạo tài khoản mới';
            accountForm.elements.FullName.value = editing ? item.fullName : '';
            accountForm.elements.Email.value = editing ? item.email : '';
            accountForm.elements.Code.value = editing ? item.code : '';
            accountForm.elements.Role.value = editing ? item.role : 'DocGia';
            accountForm.elements.Status.value = editing ? item.status : 'HoatDong';
            accountForm.elements.ReaderType.value = editing && item.readerType ? item.readerType : 'SinhVien';
            accountForm.querySelector('[data-account-password-field]').hidden = editing;
            accountForm.elements.Password.required = !editing;
            var statusSelect = accountForm.elements.Status;
            var pendingOption = statusSelect.querySelector('option[value="ChoXacNhan"]');
            if (pendingOption) { pendingOption.hidden = !(editing && item.status === 'ChoXacNhan'); }
            toggleReaderType();
            accountDialog.showModal();
        }
        function toggleReaderType() {
            var isReader = accountForm.elements.Role.value === 'DocGia';
            accountForm.querySelector('[data-reader-type-field]').hidden = !isReader;
            accountForm.elements.ReaderType.disabled = !isReader;
        }
        accountRoot.querySelector('[data-account-create]').addEventListener('click', function () { openAccountDialog(null); });
        accountRoot.querySelector('[data-account-reset]').addEventListener('click', function () {
            accountKeyword.value = ''; accountRole.value = ''; accountStatus.value = ''; loadAccounts();
        });
        accountKeyword.addEventListener('input', applyAccountSearch);
        accountRole.addEventListener('change', loadAccounts);
        accountStatus.addEventListener('change', loadAccounts);
        accountRoot.querySelector('[data-account-prev]').addEventListener('click', function () { accountPage--; renderAccountRows(); });
        accountRoot.querySelector('[data-account-next]').addEventListener('click', function () { accountPage++; renderAccountRows(); });
        accountForm.elements.Role.addEventListener('change', toggleReaderType);
        accountForm.addEventListener('submit', async function (event) {
            event.preventDefault(); clearAccountErrors();
            var values = {
                fullName: accountForm.elements.FullName.value.trim(),
                email: accountForm.elements.Email.value.trim(),
                code: accountForm.elements.Code.value.trim(),
                role: accountForm.elements.Role.value,
                status: accountForm.elements.Status.value,
                readerType: accountForm.elements.Role.value === 'DocGia' ? accountForm.elements.ReaderType.value : null
            };
            var editing = !!accountForm.dataset.editId;
            if (!editing) { values.password = accountForm.elements.Password.value; }
            var save = accountForm.querySelector('[data-account-save]');
            save.disabled = true; save.classList.add('is-loading');
            try {
                var url = '/api/admin/accounts' + (editing ? '/' + encodeURIComponent(accountForm.dataset.editId) : '');
                await accountRequest(url, { method: editing ? 'PUT' : 'POST', body: JSON.stringify(values) });
                accountDialog.close(); accountToast(editing ? 'Đã cập nhật tài khoản.' : 'Đã tạo tài khoản.');
                await loadAccounts();
            } catch (error) {
                var errors = error.body && error.body.errors;
                if (errors) {
                    Object.keys(errors).forEach(function (key) {
                        var message = Array.isArray(errors[key]) ? errors[key][0] : errors[key];
                        setAccountError(key.charAt(0).toUpperCase() + key.slice(1), message);
                    });
                    var summary = accountForm.querySelector('[data-account-form-error]');
                    summary.textContent = 'Vui lòng kiểm tra lại các trường được đánh dấu.'; summary.hidden = false;
                } else {
                    var formError = accountForm.querySelector('[data-account-form-error]');
                    formError.textContent = error.message; formError.hidden = false;
                }
            } finally {
                save.disabled = false; save.classList.remove('is-loading');
            }
        });
        accountRows.addEventListener('click', async function (event) {
            var button = event.target.closest('[data-account-action]');
            if (!button) { return; }
            var id = Number(button.getAttribute('data-account-id'));
            var action = button.getAttribute('data-account-action');
            if (action === 'edit') {
                button.disabled = true;
                try { openAccountDialog(await accountRequest('/api/admin/accounts/' + id)); }
                catch (error) { accountToast(error.message, 'error'); }
                finally { button.disabled = false; }
                return;
            }
            var confirmation = button.getAttribute('data-account-confirm');
            if (confirmation && !window.confirm(confirmation)) { return; }
            button.disabled = true;
            try {
                await accountRequest('/api/admin/accounts/' + id + '/' + action, { method: 'POST' });
                accountToast(action === 'approve' ? 'Đã duyệt tài khoản.' : action === 'lock' ? 'Đã khóa tài khoản.' : 'Đã mở khóa tài khoản.');
                await loadAccounts();
            } catch (error) {
                accountToast(error.message, 'error');
                button.disabled = false;
            }
        });
        if (accountDialog) {
            accountDialog.querySelectorAll('[data-close-dialog]').forEach(function (button) {
                button.addEventListener('click', function () { accountDialog.close(); });
            });
        }
        loadAccounts().then(async function () {
            var editId = accountRoot.getAttribute('data-edit-id');
            if (editId) {
                try { openAccountDialog(await accountRequest('/api/admin/accounts/' + editId)); }
                catch (error) { accountToast(error.message, 'error'); }
            } else if (accountRoot.getAttribute('data-create') === 'true') {
                openAccountDialog(null);
            }
        });
    }

    // Server trả lại trang kèm lỗi / gợi ý gộp → tự mở lại hộp thoại tương ứng.
    document.querySelectorAll('dialog[data-open-on-load="true"]').forEach(function (dialog) {
        if (typeof dialog.showModal === 'function') { dialog.showModal(); }
    });

    // Đóng popup xong thì đưa con trỏ về ô chỉ định (vd ô quét) và bôi đen sẵn để quét lại ghi đè mã sai.
    document.querySelectorAll('dialog[data-return-focus]').forEach(function (dialog) {
        dialog.addEventListener('close', function () {
            var target = document.getElementById(dialog.getAttribute('data-return-focus'));
            if (target) { target.focus(); if (typeof target.select === 'function') { target.select(); } }
        });
    });
})();
