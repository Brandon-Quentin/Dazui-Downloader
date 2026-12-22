async function check() {
  const s = await chrome.runtime.sendMessage("status");
  const [title,text] = !s.pages ? ["等待视频页面","打开或刷新 Pornhub 的视频页或列表页。"] :
    s.connected ? ["已连接","复制地址栏网址或右键复制视频链接，再到大嘴下载器粘贴。"] :
    s.native ? ["等待下载器","打开大嘴下载器，在「设置 → 保存与下载」中开启复制预取。"] :
    ["未连接","请确认已注册本地通信组件，并重新加载扩展。"];
  document.querySelector("h2").textContent=title;document.querySelector("p").textContent=text;
}
check();setInterval(check,1200);
