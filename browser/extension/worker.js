const pages = new Set(), requests = new Map();
let native, connected = false, retry;
function connect() {
  if (native || !pages.size) return;
  const port = native = chrome.runtime.connectNative("com.dazui.preview");
  port.onDisconnect.addListener(() => {
    void chrome.runtime.lastError;
    if (native !== port) return;
    native = undefined;
    connected = false;
    clearTimeout(retry);
    if (pages.size) retry = setTimeout(connect, 10000);
  });
  port.onMessage.addListener(msg => {
    if ("connected" in msg) { connected = msg.connected; return; }
    const {id,key} = msg;
    if (!/^[a-f0-9]{32}$/.test(id) || !/^[\w-]{6,32}$/.test(key)) return;
    const job = {id,port,waiting:new Set(pages)};
    requests.set(id,job);
    setTimeout(() => requests.delete(id),2500);
    for (const page of pages) page.postMessage({id,key});
  });
}
function send(job,fields) {
  if (job.port !== native || !requests.has(job.id)) return;
  job.port.postMessage({id:job.id,...fields});
  if (fields.done) requests.delete(job.id);
}
function valid(raw) {
  try {
    const u = new URL(raw);
    return raw.length <= 4096 && u.protocol === "https:" && !u.username && !u.password &&
      !u.port && u.hostname.endsWith(".phncdn.com");
  } catch { return false; }
}
// Prefer the original loaded pixels. For a tainted canvas use the CDN cache, without cookies.
async function cachedImage(url) {
  const response = await fetch(url,{cache:"force-cache",credentials:"omit",redirect:"error",
    referrerPolicy:"no-referrer",signal:AbortSignal.timeout(1400)});
  if (!response.ok || !/^image\/(jpeg|png|webp|avif)\b/i.test(response.headers.get("content-type"))) return;
  const size = Number(response.headers.get("content-length"));
  if (!size || size > 4194304) return;
  const blob = await response.blob();
  if (blob.size > 4194304) return;
  const bitmap = await createImageBitmap(blob);
  try {
    if (bitmap.width < 144 || bitmap.height < 80) return;
    const scale = Math.min(1,1280 / Math.max(bitmap.width,bitmap.height));
    const canvas = new OffscreenCanvas(Math.round(bitmap.width*scale), Math.round(bitmap.height*scale));
    canvas.getContext("2d").drawImage(bitmap,0,0,canvas.width,canvas.height);
    const jpg = await canvas.convertToBlob({type:"image/jpeg",quality:.93});
    if (jpg.size > 510000) return;
    const bytes = new Uint8Array(await jpg.arrayBuffer());
    let bin = "";
    for(let i=0;i<bytes.length;i+=16384) bin+=String.fromCharCode(...bytes.subarray(i,i+16384));
    return btoa(bin);
  } finally { bitmap.close(); }
}
async function response(page,msg) {
  const job = requests.get(msg.id);
  if (!job || !job.waiting.delete(page) || job.selected) return;
  if (msg.title && !job.title) job.title = msg.title;
  if (!msg.title || !valid(msg.url)) {
    if (!job.waiting.size) send(job,{title:job.title,done:true});
    return;
  }
  job.selected = true;
  if (msg.jpg) { send(job,{title:msg.title,jpg:msg.jpg,done:true}); return; }
  send(job,{title:msg.title});
  let jpg;
  try { jpg = await cachedImage(msg.url); } catch {}
  send(job,{jpg,done:true});
}
chrome.runtime.onConnect.addListener(page => {
  if (page.name !== "preview" || page.sender.id !== chrome.runtime.id ||
      page.sender.frameId !== 0 || !/^https:\/\/(?:[\w-]+\.)*pornhub\.com\//i.test(page.sender.url)) return;
  pages.add(page); connect();
  page.onMessage.addListener(msg => response(page,msg));
  page.onDisconnect.addListener(() => {
    pages.delete(page);
    if (!pages.size) {
      native?.disconnect(); native=undefined; connected=false;
      requests.clear(); clearTimeout(retry);
    }
  });
});
chrome.runtime.onMessage.addListener((m,s,reply) => {
  if (m === "status") { connect(); reply({pages:pages.size, native:!!native, connected}); }
});
