(() => {
  const input = document.getElementById('barcodeInput');
  const add = document.getElementById('addBarcode');
  const lines = document.getElementById('cartLines');
  const total = document.getElementById('cartTotal');
  const msg = document.getElementById('scanMessage');
  const form = document.getElementById('checkoutForm');
  const startCameraBtn = document.getElementById('startCameraScan');
  const stopCameraBtn = document.getElementById('stopCameraScan');
  const cameraBox = document.getElementById('cameraBox');
  const video = document.getElementById('cameraPreview');
  const cameraHint = document.getElementById('cameraHint');
  let cameraStatus = document.getElementById('cameraStatus');

  if (!input || !add || !lines || !total || !form) return;
  function ensureCameraStatus() {
    if (cameraStatus) return cameraStatus;
    if (!cameraBox) return null;
    cameraStatus = document.createElement('p');
    cameraStatus.id = 'cameraStatus';
    cameraStatus.className = 'muted';
    if (cameraHint && cameraHint.parentNode === cameraBox) cameraBox.insertBefore(cameraStatus, cameraHint);
    else cameraBox.appendChild(cameraStatus);
    return cameraStatus;
  }

  function setStatus(text) {
    const el = ensureCameraStatus();
    if (el) el.textContent = text || '';
  }

  function cameraConstraints() {
    return {
      video: {
        facingMode: { ideal: 'environment' },
        width: { ideal: 1920 },
        height: { ideal: 1080 },
        frameRate: { ideal: 30 }
      },
      audio: false
    };
  }

  async function requestContinuousFocus() {
    const track = mediaStream && mediaStream.getVideoTracks()[0];
    if (!track || typeof track.getCapabilities !== 'function' || typeof track.applyConstraints !== 'function') return;
    try {
      const capabilities = track.getCapabilities();
      if (capabilities.focusMode && capabilities.focusMode.includes('continuous')) {
        await track.applyConstraints({ advanced: [{ focusMode: 'continuous' }] });
      }
    } catch {
    }
  }

  const cart = [];
  const scanFormats = ['ean_13', 'ean_8', 'code_128', 'code_39', 'upc_a', 'upc_e', 'itf', 'qr_code'];

  let mediaStream = null;
  let scanTimer = null;
  let zxingTimer = null;
  let detector = null;
  let nativeDetectionInProgress = false;
  let zxingReader = null;
  const zxingCanvas = document.createElement('canvas');
  const zxingImage = document.createElement('img');
  let zxingFrameInProgress = false;
  let zxingFramesScanned = 0;
  let scanning = false;
  let lookupInProgress = false;
  let cameraRequest = 0;
  let lastScan = { value: '', at: 0 };
  let lastSeenAt = 0;
  let lenientEanChecksum = false;

  function money(value) {
    return Number(value || 0).toFixed(2) + ' EGP';
  }

  function render() {
    lines.innerHTML = '';
    let sum = 0;

    if (cart.length) {
      const header = document.createElement('div');
      header.className = 'cart-row cart-head';
      header.innerHTML = '<div><b>Product</b></div><div><b>Qty</b></div><div><b>Subtotal</b></div><div></div>';
      lines.appendChild(header);
    }

    cart.forEach((product, index) => {
      sum += product.price * product.qty;

      const row = document.createElement('div');
      row.className = 'cart-row';

      const name = document.createElement('div');
      const title = document.createElement('b');
      title.textContent = product.name;
      const meta = document.createElement('small');
      meta.textContent = [
        product.barcode || '',
        money(product.price),
        'Available: ' + product.available
      ].join(' - ');
      name.append(title, document.createElement('br'), meta);

      const qty = document.createElement('input');
      qty.type = 'number';
      qty.min = '1';
      qty.max = String(product.available);
      qty.value = String(product.qty);
      qty.className = 'qty-input';
      qty.title = 'Edit quantity';
      qty.addEventListener('change', () => {
        const next = Number(qty.value);
        product.qty = Math.max(1, Math.min(product.available, Number.isFinite(next) ? Math.floor(next) : 1));
        render();
      });

      const price = document.createElement('strong');
      price.textContent = money(product.price * product.qty);

      const remove = document.createElement('button');
      remove.type = 'button';
      remove.className = 'link-danger';
      remove.textContent = 'Remove';
      remove.addEventListener('click', () => {
        cart.splice(index, 1);
        render();
        input.focus();
      });

      row.append(name, qty, price, remove);
      lines.appendChild(row);

      const fields = {
        ProductId: product.id,
        Quantity: product.qty,
        ProductName: product.name,
        UnitPrice: product.price,
        Available: product.available
      };
      Object.keys(fields).forEach(key => {
        const hidden = document.createElement('input');
        hidden.type = 'hidden';
        hidden.name = `Items[${index}].${key}`;
        hidden.value = String(fields[key]);
        lines.appendChild(hidden);
      });
    });

    total.textContent = money(sum);
  }

  async function addBarcodeValue(code, source) {
    const normalized = String(code || '').trim();
    if (!normalized || lookupInProgress) return;

    lookupInProgress = true;
    if (msg) msg.textContent = source === 'camera' ? 'Barcode detected. Looking up product...' : 'Looking up barcode...';

    try {
      const response = await fetch('/Products/FindByBarcode?barcode=' + encodeURIComponent(normalized));
      if (!response.ok) throw new Error('Barcode not found in the product catalog.');
      const product = await response.json();
      if (!product || !product.id) throw new Error('Invalid product response.');
      if (product.available <= 0) throw new Error('This product is out of stock.');

      const existing = cart.find(item => item.id === product.id);
      if (existing) {
        if (existing.qty >= existing.available) throw new Error('No more stock is available for this product.');
        existing.qty += 1;
      } else {
        cart.push({
          id: product.id,
          name: product.name,
          barcode: product.barcode,
          price: Number(product.price),
          available: Number(product.available),
          qty: 1
        });
      }

      if (msg) msg.textContent = source === 'camera' ? 'Scanned: ' + product.name : 'Product added to cart.';
      if (source === 'camera') setStatus('Added ' + product.name + ' to the cart. Keep scanning.');
      input.value = '';
      render();
    } catch (error) {
      const reason = error.message || 'Could not add product.';
      if (msg) msg.textContent = source === 'camera' ? 'Barcode ' + normalized + ': ' + reason : reason;
      if (source === 'camera') setStatus('Barcode ' + normalized + ' was read, but ' + reason);
    } finally {
      lookupInProgress = false;
      if (source !== 'camera') input.focus();
    }
  }

  function addProduct() {
    addBarcodeValue(input.value, 'manual');
  }
  function acceptCode(value) {
    const code = String(value || '').trim();
    if (!code || lookupInProgress) return;
    lastSeenAt = Date.now();
    if (code === lastScan.value) return;
    lastScan = { value: code, at: lastSeenAt };
    setStatus('Barcode read: ' + code + '. Looking up the product...');
    addBarcodeValue(code, 'camera');
  }
  function noteNoCode() {
    if (lastScan.value && Date.now() - lastSeenAt > 1200) {
      lastScan = { value: '', at: 0 };
    }
  }

  function stopCamera(message) {
    cameraRequest++;
    scanning = false;
    if (scanTimer) {
      clearInterval(scanTimer);
      scanTimer = null;
    }
    if (zxingTimer) {
      clearInterval(zxingTimer);
      zxingTimer = null;
    }
    if (zxingReader && typeof zxingReader.reset === 'function') {
      try { zxingReader.reset(); } catch { }
    }
    if (mediaStream) {
      mediaStream.getTracks().forEach(track => track.stop());
      mediaStream = null;
    }
    if (video) {
      try { video.pause(); } catch { }
      video.srcObject = null;
    }
    if (cameraBox) cameraBox.style.display = 'none';
    lastScan = { value: '', at: 0 };
    lastSeenAt = 0;
    setStatus('');
    if (message && msg) msg.textContent = message;
  }

  async function scanLoop() {
    if (!scanning || !detector || !video || video.readyState < 2 || nativeDetectionInProgress) return;
    nativeDetectionInProgress = true;
    try {
      const barcodes = await detector.detect(video);
      if (!barcodes || !barcodes.length) {
        if (!zxingReader) noteNoCode();
        return;
      }
      acceptCode(barcodes[0].rawValue);
    } catch {
    } finally {
      nativeDetectionInProgress = false;
    }
  }

  async function createDetector() {
    let formats = scanFormats;
    if (typeof BarcodeDetector.getSupportedFormats === 'function') {
      try {
        const supported = await BarcodeDetector.getSupportedFormats();
        const filtered = scanFormats.filter(format => supported.includes(format));
        if (filtered.length) formats = filtered;
      } catch {
      }
    }
    return new BarcodeDetector({ formats });
  }

  async function nativeDetectorAvailable() {
    if (typeof window.BarcodeDetector !== 'function') return false;
    if (typeof BarcodeDetector.getSupportedFormats !== 'function') return true;
    try {
      const supported = await BarcodeDetector.getSupportedFormats();
      return scanFormats.some(format => supported.includes(format));
    } catch {
      return true;
    }
  }

  function zxingAvailable() {
    return !!(window.ZXing && typeof window.ZXing.BrowserMultiFormatReader === 'function');
  }

  let zxingLoadPromise = null;
  function ensureZxing() {
    if (zxingAvailable()) return Promise.resolve(true);
    if (!zxingLoadPromise) {
      zxingLoadPromise = new Promise(resolve => {
        const script = document.createElement('script');
        script.src = '/lib/zxing.min.js';
        script.onload = () => resolve(zxingAvailable());
        script.onerror = () => resolve(false);
        document.head.appendChild(script);
      });
    }
    return zxingLoadPromise;
  }

  function createZxingReader() {
    const Z = window.ZXing;
    const hints = new Map();
    hints.set(Z.DecodeHintType.POSSIBLE_FORMATS, [
      Z.BarcodeFormat.EAN_13,
      Z.BarcodeFormat.EAN_8,
      Z.BarcodeFormat.CODE_128,
      Z.BarcodeFormat.CODE_39,
      Z.BarcodeFormat.UPC_A,
      Z.BarcodeFormat.UPC_E,
      Z.BarcodeFormat.ITF,
      Z.BarcodeFormat.QR_CODE
    ]);
    hints.set(Z.DecodeHintType.TRY_HARDER, true);
    return new Z.BrowserMultiFormatReader(hints, 400);
  }
  function enableLenientEanChecksum() {
    if (lenientEanChecksum) return true;
    const Z = window.ZXing;
    const base = Z && Z.EAN13Reader ? Object.getPrototypeOf(Z.EAN13Reader) : null;
    if (!base || typeof base.checkChecksum !== 'function') return false;
    try {
      base.checkChecksum = () => true;
      lenientEanChecksum = true;
      return true;
    } catch {
      return false;
    }
  }

  async function startZxingCamera(requestId) {
    zxingReader = createZxingReader();
    setStatus('Starting the camera...');
    mediaStream = await navigator.mediaDevices.getUserMedia(cameraConstraints());
    if (requestId !== cameraRequest) { stopCamera(); return false; }
    await requestContinuousFocus();

    video.srcObject = mediaStream;
    await video.play();
    if (requestId !== cameraRequest) { stopCamera(); return false; }
    if (video.readyState < 2) {
      await new Promise(resolve => video.addEventListener('loadeddata', resolve, { once: true }));
    }

    scanning = true;
    setStatus('Scanning the live video... Hold the barcode 20-30 cm away, flat and in focus.');
    zxingFramesScanned = 0;
    zxingTimer = setInterval(zxingScanLoop, 350);
    return true;
  }

  async function zxingScanLoop() {
    if (!scanning || !zxingReader || !video || zxingFrameInProgress || video.readyState < 2) return;
    zxingFrameInProgress = true;
    try {
      if (zxingImage.complete && zxingImage.naturalWidth) {
        try {
          const result = zxingReader.decode(zxingImage);
          zxingFramesScanned = 0;
          acceptCode(result.getText());
        } catch {
          let decoded = false;
          if (!lenientEanChecksum && enableLenientEanChecksum()) {
            try {
              const result = zxingReader.decode(zxingImage);
              zxingFramesScanned = 0;
              acceptCode(result.getText());
              decoded = true;
            } catch { }
          }
          if (!decoded) {
            noteNoCode();
            zxingFramesScanned += 1;
          }
        }
        zxingImage.removeAttribute('src');
      }
      const sourceWidth = video.videoWidth;
      const sourceHeight = video.videoHeight;
      const sx = 0;
      const sy = 0;
      const sw = sourceWidth;
      const sh = sourceHeight;
      const scale = 1.5;
      zxingCanvas.width = Math.round(sw * scale);
      zxingCanvas.height = Math.round(sh * scale);
      const context = zxingCanvas.getContext('2d', { willReadFrequently: true });
      context.imageSmoothingEnabled = false;
      context.filter = zxingFramesScanned % 2 === 0 ? 'grayscale(1) contrast(1.5)' : 'none';
      context.drawImage(video, sx, sy, sw, sh, 0, 0, zxingCanvas.width, zxingCanvas.height);
      context.filter = 'none';
      zxingImage.src = zxingCanvas.toDataURL('image/png');

      if (zxingFramesScanned > 0 && zxingFramesScanned % 10 === 0) {
        setStatus('Scanner is active; no barcode found in ' + zxingFramesScanned + ' frames (' + sourceWidth + 'x' + sourceHeight + '). Keep the full barcode and its white margins in view.');
      }
    } catch (error) {
      setStatus('Barcode image processing failed: ' + (error.message || 'unknown error'));
    } finally {
      zxingFrameInProgress = false;
    }
  }

  function cameraErrorMessage(error) {
    const name = error && error.name ? error.name : '';
    if (name === 'NotAllowedError' || name === 'SecurityError') {
      return 'Camera permission was denied. Allow camera access from the browser address bar, then try again.';
    }
    if (name === 'NotFoundError' || name === 'DevicesNotFoundError') {
      return 'No camera was found on this device.';
    }
    if (name === 'NotReadableError' || name === 'TrackStartError') {
      return 'The camera is busy in another app. Close it and try again.';
    }
    return (error && error.message) || 'Could not start camera scanning.';
  }

  async function startCamera() {
    if (scanning) return;

    if (!window.isSecureContext && location.hostname !== 'localhost' && location.hostname !== '127.0.0.1') {
      stopCamera('Camera scanning requires HTTPS (or localhost). You can still type the barcode or use a USB scanner.');
      return;
    }
    if (!navigator.mediaDevices || !navigator.mediaDevices.getUserMedia) {
      stopCamera('Camera API is not available in this browser.');
      return;
    }
    const useZxing = await ensureZxing();
    const useNative = await nativeDetectorAvailable();
    if (!useNative && !useZxing) {
      stopCamera('Camera barcode scanning is unavailable: this browser has no built-in decoder and zxing.min.js did not load. Type the barcode or use a USB scanner.');
      return;
    }

    startCameraBtn.disabled = true;
    const requestId = ++cameraRequest;
    try {
      lastScan = { value: '', at: 0 };
      lastSeenAt = 0;

      if (useZxing) {
        if (cameraBox) cameraBox.style.display = 'block';
        const started = await startZxingCamera(requestId);
        if (!started) return;
        if (useNative) {
          try { detector = await createDetector(); } catch { detector = null; }
        }
        if (msg) msg.textContent = detector
          ? 'Camera is active (ZXing + built-in fallback). Point it at the barcode.'
          : 'Camera is active (ZXing decoder). Point it at the barcode.';
      } else if (useNative) {
        detector = detector || await createDetector();
        mediaStream = await navigator.mediaDevices.getUserMedia(cameraConstraints());
        if (requestId !== cameraRequest) { stopCamera(); return; }
        await requestContinuousFocus();

        video.srcObject = mediaStream;
        await video.play();
        if (requestId !== cameraRequest) { stopCamera(); return; }

        if (cameraBox) cameraBox.style.display = 'block';
        scanning = true;
        setStatus('Camera ready. Hold the barcode 10-20 cm away and keep it steady.');
        if (msg) msg.textContent = 'Camera is active (built-in decoder). Point it at the barcode.';
      }

      if (cameraHint) cameraHint.textContent = 'Move closer until the barcode fills about half the preview width, but back off if it looks blurry. Keep the code flat and parallel, with its white margins visible; avoid glare.';

      if (useNative && detector) {
        if (scanTimer) clearInterval(scanTimer);
        scanTimer = setInterval(scanLoop, 600);
      }
    } catch (error) {
      stopCamera(cameraErrorMessage(error));
    } finally {
      startCameraBtn.disabled = false;
    }
  }

  add.addEventListener('click', addProduct);
  input.addEventListener('keydown', event => {
    if (event.key === 'Enter') {
      event.preventDefault();
      addProduct();
    }
  });
  if (startCameraBtn) startCameraBtn.addEventListener('click', () => {
    startCamera().catch(error => stopCamera(cameraErrorMessage(error)));
  });
  if (stopCameraBtn) stopCameraBtn.addEventListener('click', () => stopCamera('Camera stopped.'));

  form.addEventListener('submit', event => {
    if (!cart.length) {
      event.preventDefault();
      if (msg) msg.textContent = 'Add at least one product before checkout.';
      input.focus();
      return;
    }
    stopCamera();
  });

  window.addEventListener('beforeunload', () => stopCamera());
  render();
})();
