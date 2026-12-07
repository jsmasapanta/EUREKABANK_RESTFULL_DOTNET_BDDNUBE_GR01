// Pagar con QR (mashup): lee el QR del comercio con html5-qrcode (cámara o foto) y lo envía a /Mashup/PagoQr?codigo=...
// El servidor del banco identifica al comercio; este archivo no conoce cuentas ni claves.
(function () {
  const lector = document.getElementById('lector');
  if (!lector) return; // ya se está en el paso 2 (formulario del pago)

  const aviso = document.getElementById('avisoCamara');
  const formulario = document.getElementById('formCodigo');
  const campo = document.getElementById('Codigo');
  let escaner = null;

  function enviar(texto) {
    campo.value = texto.trim();
    formulario.submit();
  }

  if (typeof Html5Qrcode === 'undefined') {
    aviso.textContent = 'No se pudo cargar el lector de QR (sin internet). Escriba el código a mano.';
    return;
  }
  escaner = new Html5Qrcode('lector');

  // La cámara solo se permite en páginas seguras (https o localhost): desde otra PC por http se usa la foto.
  if (!window.isSecureContext) {
    aviso.textContent = 'La cámara del navegador solo funciona con https o en localhost. Use "Subir foto del QR" o escriba el código.';
    document.getElementById('btnCamara').disabled = true;
  }

  document.getElementById('btnCamara').onclick = async () => {
    try {
      await escaner.start({ facingMode: 'environment' }, { fps: 10, qrbox: 230 }, async texto => {
        await escaner.stop();
        enviar(texto);
      });
      aviso.textContent = 'Apunte la cámara al código QR del comercio.';
    } catch (e) {
      aviso.textContent = 'No se pudo abrir la cámara (' + (e.message || e) + '). Use la foto o escriba el código.';
    }
  };

  document.getElementById('archivoQr').onchange = async ev => {
    const archivo = ev.target.files[0];
    if (!archivo) return;
    try {
      enviar(await escaner.scanFile(archivo, true));
    } catch {
      aviso.textContent = 'No se encontró un código QR en la imagen. Pruebe con otra foto más nítida.';
    }
  };
})();

function confirmarPago() {
  const importe = document.getElementById('Importe').value.trim();
  const cuenta = document.getElementById('Cuenta').value.trim();
  return confirm('¿Pagar $ ' + importe + ' desde la cuenta ' + cuenta + '?');
}
