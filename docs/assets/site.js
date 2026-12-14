(() => {
  const body = document.body;
  const toggle = document.querySelector('[data-language-toggle]');
  const setLanguage = (language) => {
    const value = language === 'zh' ? 'zh' : 'en';
    body.dataset.language = value;
    document.documentElement.lang = value === 'zh' ? 'zh-Hant' : 'en';
    if (toggle) {
      toggle.textContent = value === 'zh' ? 'EN' : '繁中';
      toggle.setAttribute('aria-label', value === 'zh' ? 'Switch to English' : '切換為繁體中文');
    }
    try { localStorage.setItem('sif-site-language', value); } catch (_) {}
  };
  let language = 'en';
  try { language = localStorage.getItem('sif-site-language') || 'en'; } catch (_) {}
  setLanguage(language);
  toggle?.addEventListener('click', () => setLanguage(body.dataset.language === 'zh' ? 'en' : 'zh'));

  const copyButton = document.getElementById('copy-repository');
  copyButton?.addEventListener('click', async () => {
    const url = document.getElementById('repository-url')?.textContent?.trim() || '';
    const status = document.getElementById('copy-status');
    try {
      await navigator.clipboard.writeText(url);
      if (status) status.textContent = body.dataset.language === 'zh' ? '已複製網址。' : 'URL copied.';
    } catch (_) {
      if (status) status.textContent = body.dataset.language === 'zh' ? '無法自動複製，請手動選取網址。' : 'Copy unavailable. Please select the URL manually.';
    }
  });
})();