// Form sayfaları: yazdır düğmesi ve dönem seçiminde otomatik gönderim (CSP: satır içi betik yok)
document.addEventListener('click', function (e) {
  var b = e.target.closest('[data-print]');
  if (b) { e.preventDefault(); window.print(); }
});
document.addEventListener('change', function (e) {
  if (e.target.matches('[data-autosubmit]') && e.target.form) { e.target.form.submit(); }
});
