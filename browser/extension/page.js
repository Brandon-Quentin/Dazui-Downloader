// Only respond to the downloader. Never scan tabs or send URLs on navigation.
(() => {
  const videoKey = raw => {
    try {
      const u = new URL(raw, location.href);
      if (u.protocol === "https:" && /(^|\.)pornhub\.com$/.test(u.hostname) &&
          u.pathname === "/view_video.php") return u.searchParams.get("viewkey");
    } catch {}
  };
  const clean = s => (s || "").replace(/\s+/g, " ").trim().slice(0, 500);
  function art(raw) {
    try {
      const u = new URL(raw, location.href);
      if (u.protocol === "https:" && u.hostname.endsWith(".phncdn.com") &&
          !u.username && !u.password && !u.port && u.href.length < 4096) return u.href;
    } catch {}
  }
  function find(key) {
    if (videoKey(location.href) === key) {
      const meta = name => document.querySelector('meta[property="og:' + name + '"]')?.content;
      const title = clean(meta("title") || document.querySelector("h1")?.textContent || document.title)
        .replace(/\s+[-|–]\s+Pornhub(?:\.com)?$/i, "");
      const url = art(meta("image")) || art(document.querySelector("video[poster]")?.poster);
      const img = url && Array.from(document.images).find(i => i.currentSrc === url || i.src === url);
      return {title, url, img};
    }
    const anchors = Array.from(document.querySelectorAll('a[href*="viewkey=' + key + '"]'))
      .filter(a => videoKey(a.href) === key);
    if (!anchors.length) return;
    const card = anchors.find(a => a.querySelector("img")) || anchors[0];
    const img = card.querySelector("img");
    const label = anchors.find(a => a.title) || anchors.find(a => clean(a.textContent));
    const title = clean(label?.title || img?.alt || label?.textContent);
    const url = art(img?.currentSrc) || art(img?.dataset.src) || art(img?.dataset.thumb_url) || art(img?.src);
    return {title, url, img};
  }
  function pixels(img) {
    if (!img?.complete || img.naturalWidth < 144 || img.naturalHeight < 80) return;
    // A cross-origin image without CORS cannot be read via canvas.
    try {
      const canvas = document.createElement("canvas");
      const scale = Math.min(1, 1280 / Math.max(img.naturalWidth, img.naturalHeight));
      canvas.width = Math.round(img.naturalWidth * scale);
      canvas.height = Math.round(img.naturalHeight * scale);
      canvas.getContext("2d").drawImage(img, 0, 0, canvas.width, canvas.height);
      const data = canvas.toDataURL("image/jpeg", 0.93);
      if (data.length < 700000) return data.split(",")[1];
    } catch {}
  }
  function attach() {
    if (!chrome.runtime?.id) return;
    const port = chrome.runtime.connect({name:"preview"});
    port.onMessage.addListener(({id,key}) => {
      if (!/^[\w-]{6,32}$/.test(key)) return;
      const result = find(key);
      if (!result?.title) { port.postMessage({id}); return; }
      const {title,url,img} = result;
      port.postMessage({id,title,url, jpg:url ? pixels(img) : undefined});
    });
    port.onDisconnect.addListener(() => {
      void chrome.runtime.lastError;
      if (chrome.runtime?.id) setTimeout(attach, 1500);
    });
  }
  attach();
})();
