import { useEffect, useRef, useState } from "react";

const PREFERRED_FORMATS = [
  "ean_13",
  "ean_8",
  "upc_a",
  "upc_e",
  "code_128",
  "code_39",
  "itf",
  "qr_code",
];

// Modal that opens the device front camera and scans barcodes using the browser BarcodeDetector API
export default function CameraScannerModal({
  isOpen,
  onClose,
  onBarcodeDetected,
}) {
  const videoRef = useRef(null);
  const streamRef = useRef(null);
  const handledRef = useRef(false);
  const onDetectedRef = useRef(onBarcodeDetected);

  useEffect(() => {
    onDetectedRef.current = onBarcodeDetected;
  }, [onBarcodeDetected]);

  const [cameraError, setCameraError] = useState("");
  const [cameraStatus, setCameraStatus] = useState("Starting front camera...");
  const [detectorSupported, setDetectorSupported] = useState(true);
  const [manualFallback, setManualFallback] = useState("");

  useEffect(() => {
    if (!isOpen) {
      return undefined;
    }

    let cancelled = false;
    let scanIntervalId = null;
    handledRef.current = false;
    setCameraError("");
    setCameraStatus("Starting front camera...");
    setManualFallback("");

    function stopCameraStream() {
      if (scanIntervalId) {
        clearInterval(scanIntervalId);
        scanIntervalId = null;
      }
      if (streamRef.current) {
        streamRef.current.getTracks().forEach((track) => track.stop());
        streamRef.current = null;
      }
      if (videoRef.current) {
        videoRef.current.srcObject = null;
      }
    }

    async function startFrontCamera() {
      if (
        typeof navigator === "undefined" ||
        !navigator.mediaDevices ||
        !navigator.mediaDevices.getUserMedia
      ) {
        setCameraError(
          "Camera access is not supported in this browser or requires localhost/HTTPS."
        );
        return;
      }

      try {
        // Request the front-facing camera ("user")
        const stream = await navigator.mediaDevices.getUserMedia({
          video: { facingMode: "user" },
          audio: false,
        });

        if (cancelled) {
          stream.getTracks().forEach((track) => track.stop());
          return;
        }

        streamRef.current = stream;
        if (videoRef.current) {
          videoRef.current.srcObject = stream;
          await videoRef.current.play().catch(() => {});
        }

        // Check if the browser supports native BarcodeDetector
        if (typeof window === "undefined" || !("BarcodeDetector" in window)) {
          setDetectorSupported(false);
          setCameraStatus(
            "Front camera is open. Automatic barcode detection is not supported in this browser."
          );
          return;
        }

        setDetectorSupported(true);
        setCameraStatus("Point the product barcode at the front camera.");

        let formats = PREFERRED_FORMATS;
        if (typeof window.BarcodeDetector.getSupportedFormats === "function") {
          const supported = await window.BarcodeDetector.getSupportedFormats();
          const matching = PREFERRED_FORMATS.filter((fmt) =>
            supported.includes(fmt)
          );
          if (matching.length > 0) {
            formats = matching;
          }
        }

        const detector = new window.BarcodeDetector({ formats });

        scanIntervalId = setInterval(async () => {
          if (
            cancelled ||
            handledRef.current ||
            !videoRef.current ||
            videoRef.current.readyState < 2
          ) {
            return;
          }

          try {
            const barcodes = await detector.detect(videoRef.current);
            if (barcodes.length > 0 && barcodes[0].rawValue) {
              handledRef.current = true;
              const code = barcodes[0].rawValue.trim();
              stopCameraStream();
              onDetectedRef.current(code);
            }
          } catch {
            // Ignore single-frame detection errors and keep scanning
          }
        }, 250);
      } catch (error) {
        if (cancelled) {
          return;
        }
        if (error && error.name === "NotAllowedError") {
          setCameraError(
            "Camera permission was denied. Please allow camera access and try again."
          );
        } else if (error && error.name === "NotFoundError") {
          setCameraError("No front camera was found on this device.");
        } else {
          setCameraError(
            error?.message || "Could not open the front camera."
          );
        }
      }
    }

    startFrontCamera();

    return () => {
      cancelled = true;
      stopCameraStream();
    };
  }, [isOpen]);

  if (!isOpen) {
    return null;
  }

  function handleFallbackSubmit(event) {
    event.preventDefault();
    const cleanCode = manualFallback.trim();
    if (!cleanCode) {
      return;
    }
    onBarcodeDetected(cleanCode);
  }

  return (
    <div
      className="camera-overlay"
      role="dialog"
      aria-modal="true"
      aria-labelledby="camera-modal-title"
    >
      <div className="camera-modal-card">
        <div className="camera-modal-header">
          <h2 id="camera-modal-title">Front Camera Barcode Scanner</h2>
          <button
            type="button"
            className="btn btn-sm"
            onClick={onClose}
            aria-label="Close camera scanner"
          >
            Close
          </button>
        </div>

        {cameraError ? (
          <div className="pos-alert pos-alert-error camera-error-box" role="alert">
            {cameraError}
          </div>
        ) : (
          <>
            <div className="camera-video-box">
              <video
                ref={videoRef}
                className="camera-video"
                autoPlay
                playsInline
                muted
              />
              <div className="camera-scan-frame" aria-hidden="true" />
            </div>
            <p className="camera-status">{cameraStatus}</p>
          </>
        )}

        {!detectorSupported && !cameraError && (
          <form className="camera-fallback-form" onSubmit={handleFallbackSubmit}>
            <input
              type="text"
              className="scanner-input"
              placeholder="Enter barcode manually (e.g. 6221000000011)"
              value={manualFallback}
              onChange={(event) => setManualFallback(event.target.value)}
            />
            <button type="submit" className="btn btn-primary">
              Add
            </button>
          </form>
        )}

        <div className="camera-modal-footer">
          <button type="button" className="btn btn-secondary" onClick={onClose}>
            Cancel
          </button>
        </div>
      </div>
    </div>
  );
}
