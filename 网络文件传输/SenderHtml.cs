namespace 网络文件传输;

public static class SenderHtml
{
    public const string Index = """
<!doctype html>
<html lang="zh-CN">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<meta name="theme-color" content="#ffffff">
<title>文件传输接收端 - HCT 2026</title>
<style>
*{box-sizing:border-box}
:root{color-scheme:light;--ink:#222;--muted:#666;--line:#d5d9de;--blue:#2563eb;--blue-dark:#1d4ed8;}
body{margin:0;background:#fff;color:var(--ink);font-family:Inter,"Segoe UI","Microsoft YaHei",sans-serif}
.page{width:min(100%,760px);margin:0 auto;padding:32px 24px}
header{margin-bottom:24px;padding-bottom:18px;border-bottom:1px solid var(--line)}
h1{margin:0 0 4px;font-size:25px}
.subtitle{margin:0;color:var(--muted);font-size:14px}
.list-header{display:flex;align-items:center;justify-content:space-between;margin-bottom:14px}
.list-header h2{margin:0;font-size:17px}
.refresh-btn{padding:6px 14px;border:1px solid var(--line);background:#fff;color:var(--ink);font:inherit;font-size:13px;cursor:pointer}
.refresh-btn:hover{border-color:var(--blue);color:var(--blue)}
.file-list{display:flex;flex-direction:column;gap:8px}
.file-card{display:flex;align-items:center;gap:12px;padding:12px;border:1px solid var(--line);background:#fff}
.file-icon{width:36px;height:36px;display:grid;place-items:center;flex:none;color:var(--muted);font-size:11px;font-weight:700}
.file-details{flex:1;min-width:0}
.file-name{display:block;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;font-size:14px;font-weight:700}
.file-size{display:block;margin-top:4px;color:var(--muted);font-size:12px}
.download-btn{display:inline-block;padding:8px 18px;border:1px solid var(--blue);background:var(--blue);color:#fff;font-size:13px;font-weight:600;text-decoration:none}
.download-btn:hover{border-color:var(--blue-dark);background:var(--blue-dark)}
.empty{color:var(--muted);text-align:center;padding:40px 0;font-size:14px}
.error{color:#b42332;text-align:center;padding:20px 0}
</style>
</head>
<body>
<main class="page">
  <header>
    <h1>文件传输接收端</h1>
    <p class="subtitle">HCT 2026</p>
  </header>
  <div class="list-header">
    <h2>可下载文件</h2>
    <button class="refresh-btn" id="refreshBtn" type="button">刷新</button>
  </div>
  <div class="file-list" id="fileList"></div>
  <p class="empty" id="empty">暂无可用文件</p>
</main>
<script>
const POLL_INTERVAL_MS = 3000;
function escapeHtml(s){return String(s).replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));}
function formatBytes(bytes){if(bytes<1024)return bytes+' B';const units=['KB','MB','GB','TB'];let v=bytes/1024,u=0;while(v>=1024&&u<units.length-1){v/=1024;u++;}return v.toFixed(1)+' '+units[u];}
async function loadFiles(){
  const listEl=document.getElementById('fileList');
  const emptyEl=document.getElementById('empty');
  try{
    const res=await fetch('/api/files');
    if(!res.ok)throw new Error('HTTP '+res.status);
    const data=await res.json();
    const files=data.files||[];
    if(files.length===0){listEl.innerHTML='';emptyEl.hidden=false;return;}
    emptyEl.hidden=true;
    listEl.innerHTML=files.map(f=>`
      <div class="file-card">
        <div class="file-icon">FILE</div>
        <div class="file-details">
          <span class="file-name">${escapeHtml(f.name)}</span>
          <span class="file-size">${formatBytes(f.size)}</span>
        </div>
        <a class="download-btn" href="/download/${f.file_id}" download="${escapeHtml(f.name)}">下载</a>
      </div>`).join('');
  }catch(e){emptyEl.hidden=true;listEl.innerHTML=`<p class="error">加载失败：${escapeHtml(e.message)}</p>`;}
}
document.getElementById('refreshBtn').addEventListener('click',loadFiles);
loadFiles();
setInterval(loadFiles,POLL_INTERVAL_MS);
</script>
</body>
</html>
""";
}