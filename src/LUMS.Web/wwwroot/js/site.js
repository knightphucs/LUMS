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

    // Server trả lại trang kèm lỗi / gợi ý gộp → tự mở lại hộp thoại tương ứng.
    document.querySelectorAll('dialog[data-open-on-load="true"]').forEach(function (dialog) {
        if (typeof dialog.showModal === 'function') { dialog.showModal(); }
    });
})();
