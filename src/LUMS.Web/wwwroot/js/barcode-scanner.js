
(() => {
    "use strict";

    const cameraButtons = document.querySelectorAll("[data-scan-target]");

    if (!cameraButtons.length) {
        return;
    }

    // Kiểm tra ZXing và quyền truy cập camera.
    const cameraAvailable =
        window.isSecureContext &&
        window.ZXingBrowser &&
        window.ZXingBrowser.BrowserMultiFormatReader &&
        navigator.mediaDevices &&
        typeof navigator.mediaDevices.getUserMedia === "function";

    if (!cameraAvailable) {
        cameraButtons.forEach(button => {
            button.hidden = true;
        });

        console.error(
            "Barcode scanner: ZXing hoặc camera API không khả dụng."
        );
        return;
    }

    let scannerControls = null;
    let activeTarget = null;
    let currentSession = 0;

    // Tạo cửa sổ camera.
    const modal = document.createElement("div");

    modal.className = "barcode-scanner";
    modal.hidden = true;
    modal.setAttribute("role", "dialog");
    modal.setAttribute("aria-modal", "true");
    modal.setAttribute("aria-labelledby", "barcode-scanner-title");

    modal.innerHTML = `
        <div class="barcode-scanner__panel">
            <div class="barcode-scanner__header">
                <h2 class="barcode-scanner__title"
                    id="barcode-scanner-title">
                    Quét mã bằng camera
                </h2>

                <button type="button"
                        class="barcode-scanner__close"
                        data-scanner-close
                        aria-label="Đóng">
                    &times;
                </button>
            </div>

            <div class="barcode-scanner__video-wrap">
                <video class="barcode-scanner__video"
                       autoplay
                       muted
                       playsinline>
                </video>
            </div>

            <p class="barcode-scanner__status"
               role="status"
               aria-live="polite">
                Đang chuẩn bị camera...
            </p>

            <div class="barcode-scanner__actions">
                <button type="button"
                        class="btn btn--outline-muted"
                        data-scanner-close>
                    Đóng camera
                </button>
            </div>
        </div>
    `;

    document.body.appendChild(modal);

    const video = modal.querySelector("video");
    const status = modal.querySelector(".barcode-scanner__status");
    const closeButtons =
        modal.querySelectorAll("[data-scanner-close]");

    function setStatus(message) {
        status.textContent = message;
    }

    function stopCamera() {
        if (scannerControls) {
            scannerControls.stop();
            scannerControls = null;
        }

        video.pause();

        if (video.srcObject) {
            video.srcObject.getTracks().forEach(track => {
                track.stop();
            });

            video.srcObject = null;
        }
    }

    function closeScanner() {
        // Vô hiệu hóa phiên quét đang chạy.
        currentSession++;

        stopCamera();

        modal.hidden = true;
        activeTarget = null;
    }
    // Điền kết quả quét vào ô nhập tương ứng.

function applyScannedValue(targetInput, value) {
    const scannedValue = String(value ?? "").trim();

    if (
        !targetInput ||
        !targetInput.isConnected ||
        !scannedValue
    ) {
        return false;
    }

    // Gán mã vào ô nhập.
    targetInput.value = scannedValue;

    // Kích hoạt sự kiện input.
    targetInput.dispatchEvent(
        new Event("input", { bubbles: true })
    );

    // Kích hoạt sự kiện change.
    targetInput.dispatchEvent(
        new Event("change", { bubbles: true })
    );

    return true;
}

    // Tự bấm đúng nút của ô vừa quét (cùng cách với phím Enter trong site.js: data-enter-submit).
    // Chỉ áp dụng cho bước xem trước/thêm vào danh sách (quét thẻ, thêm bản sao). Ô "Trả sách" không có
    // data-enter-submit nên vẫn phải bấm "Xác nhận trả sách", vì đó là thao tác ghi dữ liệu ngay.
    function submitAfterScan(input) {
        const button = document.getElementById(input.dataset.enterSubmit || "");

        if (!button || !input.form) {
            return;
        }

        if (typeof input.form.requestSubmit === "function") {
            input.form.requestSubmit(button);
        } else {
            button.click();
        }
    }

    function showCameraError(error) {
        console.error("Barcode scanner error:", error);

        if (error.name === "NotAllowedError") {
            setStatus(
                "Bạn chưa cấp quyền camera. Hãy cho phép truy cập camera trong Chrome."
            );
        } else if (error.name === "NotFoundError") {
            setStatus("Không tìm thấy camera trên thiết bị.");
        } else if (error.name === "NotReadableError") {
            setStatus(
                "Camera đang được ứng dụng khác sử dụng hoặc không thể khởi động."
            );
        } else if (error.name === "OverconstrainedError") {
            setStatus("Camera không hỗ trợ cấu hình được yêu cầu.");
        } else {
            setStatus(
                "Không thể mở camera: " + (error.message || "Lỗi không xác định")
            );
        }
    }

    async function openScanner(target) {
        if (!target || !target.isConnected) {
            return;
        }

        // Dừng phiên quét cũ nếu có.
        closeScanner();

        const session = ++currentSession;

        activeTarget = target;
        modal.hidden = false;

        setStatus("Đang khởi động camera...");

        try {
            /*
             * Gợi ý cho ZXing (khóa số theo DecodeHintType của thư viện, bản UMD không xuất enum này):
             * 2 = POSSIBLE_FORMATS: chỉ tìm loại mã hệ thống dùng (Code 128, QR, Code 39) nên nhận nhanh hơn;
             * 3 = TRY_HARDER: thử cả mã xoay dọc, nên không bắt buộc phải xoay ngang điện thoại.
             */
            const formats = window.ZXingBrowser.BarcodeFormat;
            const hints = new Map([
                [2, [formats.CODE_128, formats.QR_CODE, formats.CODE_39]],
                [3, true]
            ]);

            const reader =
                new window.ZXingBrowser.BrowserMultiFormatReader(hints, {
                    delayBetweenScanAttempts: 80
                });

            /*
             * Mặc định ZXing chỉ xin camera ~640x480 nên mã vạch mảnh bị nhòe.
             * Xin độ phân giải cao, ưu tiên camera sau, tự lấy nét liên tục (trình duyệt nào không
             * hỗ trợ thì bỏ qua ràng buộc đó, không báo lỗi).
             */
            const constraints = {
                audio: false,
                video: {
                    facingMode: { ideal: "environment" },
                    width: { ideal: 1920 },
                    height: { ideal: 1080 },
                    advanced: [{ focusMode: "continuous" }]
                }
            };

            const controls = await reader.decodeFromConstraints(
                constraints,
                video,
                (result, error, callbackControls) => {

                    // Không nhận kết quả từ phiên đã đóng.
                    if (
                        session !== currentSession ||
                        modal.hidden
                    ) {
                        return;
                    }

                    if (result) {
                        const scannedValue = result.getText().trim();

                        if (!scannedValue) {
                            return;
                        }

                        const targetInput = activeTarget;

                        if (
                            targetInput &&
                            targetInput.isConnected
                        ) {
                            // Điền kết quả vào đúng ô nhập.
                            targetInput.value = scannedValue;

                            targetInput.dispatchEvent(
                                new Event("input", {
                                    bubbles: true
                                })
                            );

                            targetInput.dispatchEvent(
                                new Event("change", {
                                    bubbles: true
                                })
                            );

                            setStatus(
                                "Quét thành công: " + scannedValue
                            );

                            // Giải phóng camera.
                            if (callbackControls) {
                                callbackControls.stop();
                            }

                            closeScanner();

                            // Đưa con trỏ về ô nhập.
                            targetInput.focus();

                            // Quét xong thì gửi luôn như khi máy quét USB gửi Enter (bấm "Kiểm tra" / "Thêm").
                            submitAfterScan(targetInput);

                            return;
                        }
                    }

                    // Không hiển thị lỗi NotFound liên tục,
                    // vì đây là trạng thái bình thường khi chưa thấy mã.
                }
            );

            // Trường hợp người dùng đã đóng cửa sổ
            // trong lúc camera đang khởi động.
            if (
                session !== currentSession ||
                modal.hidden
            ) {
                controls.stop();
                return;
            }

            scannerControls = controls;

            setStatus(
                "Đưa mã trước camera và giữ yên 1–2 giây. Camera laptop lấy nét xa (khoảng 30–40 cm), hình mờ thì lùi ra. Mã QR dễ quét hơn mã vạch."
            );

        } catch (error) {
            if (session === currentSession) {
                stopCamera();
                showCameraError(error);
            }
        }
    }

    // Gắn sự kiện cho cả ba nút Camera.
    cameraButtons.forEach(button => {
        button.hidden = false;

        button.addEventListener("click", () => {
            const targetId = button.dataset.scanTarget;
            const target = document.getElementById(targetId);

            if (target) {
                openScanner(target);
            }
        });
    });

    // Đóng bằng các nút X và Đóng camera.
    closeButtons.forEach(button => {
        button.addEventListener("click", closeScanner);
    });

    // Đóng khi bấm vùng tối bên ngoài.
    modal.addEventListener("click", event => {
        if (event.target === modal) {
            closeScanner();
        }
    });

    // Đóng bằng phím Escape.
    document.addEventListener("keydown", event => {
        if (event.key === "Escape" && !modal.hidden) {
            closeScanner();
        }
    });

    // Dọn camera khi rời trang.
    window.addEventListener("pagehide", closeScanner);
// Chỉ cung cấp công cụ giả lập trên máy localhost.
if (
    location.hostname === "localhost" ||
    location.hostname === "127.0.0.1"
) {
    window.__lumsBarcodeScannerTest = {
        scan(targetId, value) {
            const target = document.getElementById(targetId);

            if (!target) {
                console.error("Không tìm thấy ô nhập:", targetId);
                return false;
            }

            const success = applyScannedValue(target, value);

            if (success) {
                target.focus();

                console.log("TEST SCAN SUCCESS:", {
                    target: targetId,
                    value: target.value
                });
            }

            return success;
        }
    };

    console.log("LUMS barcode test mode enabled.");
}
    console.log(
        "Barcode scanner initialized successfully. Buttons:",
        cameraButtons.length
    );
})();
