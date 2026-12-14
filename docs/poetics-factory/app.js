(() => {
  const body = document.body;
  const languageToggle = document.querySelector('[data-language-toggle]');
  const setLanguage = (language) => {
    const value = language === 'zh' ? 'zh' : 'en';
    body.dataset.language = value;
    document.documentElement.lang = value === 'zh' ? 'zh-Hant' : 'en';
    if (languageToggle) {
      languageToggle.textContent = value === 'zh' ? 'EN' : '繁中';
      languageToggle.setAttribute('aria-label', value === 'zh' ? 'Switch to English' : '切換為繁體中文');
      languageToggle.setAttribute('aria-pressed', value === 'zh' ? 'true' : 'false');
    }
    try { localStorage.setItem('pf-site-language', value); } catch (_) {}
  };
  let savedLanguage = 'en';
  try { savedLanguage = localStorage.getItem('pf-site-language') || 'en'; } catch (_) {}
  setLanguage(savedLanguage);
  languageToggle?.addEventListener('click', () => {
    setLanguage(body.dataset.language === 'zh' ? 'en' : 'zh');
  });

  const menuButton = document.querySelector('.menu-toggle');
  const mobileNav = document.getElementById('mobile-nav');
  menuButton?.addEventListener('click', () => {
    const isOpen = menuButton.getAttribute('aria-expanded') === 'true';
    menuButton.setAttribute('aria-expanded', String(!isOpen));
    menuButton.setAttribute('aria-label', isOpen ? 'Open navigation' : 'Close navigation');
    mobileNav.hidden = isOpen;
  });
  mobileNav?.querySelectorAll('a').forEach((link) => {
    link.addEventListener('click', () => {
      mobileNav.hidden = true;
      menuButton?.setAttribute('aria-expanded', 'false');
    });
  });

  const copyText = async (value, feedbackElement, successText) => {
    try {
      await navigator.clipboard.writeText(value);
      if (feedbackElement) feedbackElement.textContent = successText;
    } catch (_) {
      if (feedbackElement) feedbackElement.textContent = 'Copy unavailable — select the text to copy.';
    }
  };
  const repoButton = document.getElementById('copy-repo');
  repoButton?.addEventListener('click', () => {
    const url = document.getElementById('repo-url')?.textContent?.trim() || '';
    const feedback = document.getElementById('copy-feedback');
    const message = body.dataset.language === 'zh' ? '已複製 Repository 網址。' : 'Repository URL copied.';
    copyText(url, feedback, message);
  });
  document.querySelectorAll('[data-copy-command]').forEach((button) => {
    button.addEventListener('click', () => {
      const command = button.getAttribute('data-copy-command') || '';
      const original = button.textContent;
      copyText(command, null, '');
      button.textContent = 'COPIED';
      window.setTimeout(() => { button.textContent = original; }, 1200);
    });
  });
})();