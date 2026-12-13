namespace 网络文件传输;

public static class ReceiverHtml
{
    public const string Index = """
<!doctype html>
<html lang="zh-CN">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<meta name="theme-color" content="#ffffff">
<title>文件传输发送端 - HCT 2026</title>
<style>
*{box-sizing:border-box}
:root{color-scheme:light;--ink:#222;--muted:#666;--line:#d5d9de;--blue:#2563eb;--blue-dark:#1d4ed8;}
body{margin:0;background:#fff;color:var(--ink);font-family:Inter,"Segoe UI","Microsoft YaHei",sans-serif}
.page{width:min(100%,760px);margin:0 auto;padding:32px 24px}
header{margin:0 0 24px;padding-bottom:18px;border-bottom:1px solid var(--line)}
h1{margin:0;font-size:25px}
p{margin:4px 0 0;color:var(--muted);font-size:14px}
.card{border:0}
.file-selection{min-height:200px;display:flex;align-items:center}
.drop-zone{width:100%;min-height:200px;padding:24px 16px;display:flex;flex-direction:column;align-items:center;justify-content:center;border:1px dashed #aab2bd;background:#fff;text-align:center}
.drop-zone:hover,.drop-zone:focus-visible,.drop-zone.dragging{border-color:var(--blue);outline:none}
.drop-title{margin:0;font-size:15px;font-weight:600}
.drop-hint{margin:6px 0 14px;color:var(--muted);font-size:13px}
.button{min-height:40px;padding:0 16px;border:1px solid var(--line);font:inherit;font-size:14px;font-weight:600;cursor:pointer}
.button:focus-visible{outline:2px solid var(--blue);outline-offset:2px}
.button-secondary{background:#fff;color:var(--ink)}
.button-secondary:hover{border-color:var(--blue);color:var(--blue)}
.button-primary{width:100%;margin-top:20px;border-color:var(--blue);background:var(--blue);color:#fff}
.button-primary:hover:not(:disabled){border-color:var(--blue-dark);background:var(--blue-dark)}
.button:disabled{opacity:.48;cursor:not-allowed}
.file-card{width:100%;display:flex;align-items:center;gap:12px;min-width:0;padding:12px;border:1px solid var(--line);background:#fff}
.file-icon{width:36px;height:36px;display:grid;place-items:center;flex:none;color:var(--muted);font-size:11px;font-weight:700}
.file-details{min-width:0;flex:1}
.file-name{display:block;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;font-size:14px;font-weight:700}
.file-size{display:block;margin-top:4px;color:var(--muted);font-size:12px}
.text-button{padding:7px;border:0;background:transparent;color:var(--muted);font:inherit;font-size:20px;cursor:pointer}
.text-button:hover{color:#c13737}
.activity-area{min-height:76px;display:flex;flex-direction:column;justify-content:center}
.status{display:flex;align-items:center;gap:8px;min-height:38px;color:var(--muted);font-size:13px;line-height:1.45}
.status-dot{width:8px;height:8px;flex:none;background:#9299a3}
.status[data-state="waiting"] .status-dot{background:#c78916}
.status[data-state="uploading"] .status-dot{background:var(--blue)}
.status[data-state="success"] .status-dot{background:#21834f}
.status[data-state="error"]{color:#b42332}
.status[data-state="error"] .status-dot{background:#b42332}
.progress-area{margin-top:4px}
.progress-label{display:flex;justify-content:space-between;margin-bottom:7px;color:var(--muted);font-size:12px}
.progress-label strong{color:var(--ink);font-variant-numeric:tabular-nums}
progress{display:block;width:100%;height:8px;overflow:hidden;border:0;background:#e5e7eb}
progress::-webkit-progress-bar{background:#e5e7eb}
progress::-webkit-progress-value{background:var(--blue)}
progress::-moz-progress-bar{background:var(--blue)}
[hidden]{display:none!important}
</style>
</head>
<body>
<main class="page">
  <header>
    <h1>文件传输发送端</h1>
    <p>HCT 2026</p>
  </header>
  <section class="card" aria-labelledby="uploadTitle">
    <div class="file-selection">
      <div class="drop-zone" id="dropZone" role="group" tabindex="0" aria-label="文件拖放区域">
        <p class="drop-title">将文件拖放到这里</p>
        <p class="drop-hint">或者</p>
        <button class="button button-secondary" id="browseButton" type="button">浏览文件</button>
      </div>
      <div class="file-card" id="fileCard" hidden>
        <div class="file-icon" aria-hidden="true">FILE</div>
        <div class="file-details">
          <strong class="file-name" id="fileName"></strong>
          <span class="file-size" id="fileSize"></span>
        </div>
        <button class="text-button" id="removeFile" type="button">×</button>
      </div>
    </div>
    <input id="file" type="file" hidden>
    <div class="activity-area">
      <div class="status" id="status" data-state="idle" role="status" aria-live="polite">
        <span class="status-dot" aria-hidden="true"></span>
        <span id="statusText">请选择一个文件</span>
      </div>
      <div class="progress-area" id="progressArea" hidden>
        <div class="progress-label">
          <span>上传进度</span>
          <strong id="progressPercent">0%</strong>
        </div>
        <progress id="uploadProgress" max="100" value="0">0%</progress>
      </div>
    </div>
    <button class="button button-primary" id="uploadButton" type="button" disabled>请求接收端确认</button>
  </section>
</main>
<script>
const POLL_INTERVAL_MS = 2000;
const POLL_MAX_ATTEMPTS = 300;
const fileInput=document.getElementById('file');
const dropZone=document.getElementById('dropZone');
const browseButton=document.getElementById('browseButton');
const fileCard=document.getElementById('fileCard');
const fileName=document.getElementById('fileName');
const fileSize=document.getElementById('fileSize');
const removeFileButton=document.getElementById('removeFile');
const statusPanel=document.getElementById('status');
const statusText=document.getElementById('statusText');
const progressArea=document.getElementById('progressArea');
const uploadProgress=document.getElementById('uploadProgress');
const progressPercent=document.getElementById('progressPercent');
const uploadButton=document.getElementById('uploadButton');
let selectedFile=null;
let isBusy=false;
function formatBytes(bytes){if(bytes<1024)return bytes+' B';const units=['KB','MB','GB','TB'];let v=bytes/1024,u=0;while(v>=1024&&u<units.length-1){v/=1024;u++;}return v.toFixed(1)+' '+units[u];}
function setStatus(message,state='idle'){statusText.textContent=message;statusPanel.dataset.state=state;}
function setBusy(busy){isBusy=busy;fileInput.disabled=busy;removeFileButton.disabled=busy;browseButton.disabled=busy;uploadButton.disabled=busy||!selectedFile;uploadButton.textContent=busy?'正在处理...':'请求接收端确认';}
function selectFile(file){if(!file||isBusy)return;selectedFile=file;fileName.textContent=file.name;fileSize.textContent=formatBytes(file.size);dropZone.hidden=true;fileCard.hidden=false;progressArea.hidden=true;uploadProgress.value=0;progressPercent.textContent='0%';setStatus('文件已就绪，等待接收端确认','idle');setBusy(false);}
function clearFile(){if(isBusy)return;selectedFile=null;fileInput.value='';fileCard.hidden=true;dropZone.hidden=false;progressArea.hidden=true;setStatus('请选择一个文件开始');setBusy(false);}
fileInput.addEventListener('change',()=>selectFile(fileInput.files[0]));
browseButton.addEventListener('click',(e)=>{e.stopPropagation();if(!isBusy)fileInput.click();});
dropZone.addEventListener('click',(e)=>{if(!e.target.closest('button')&&!isBusy)fileInput.click();});
dropZone.addEventListener('keydown',(e)=>{if((e.key==='Enter'||e.key===' ')&&!isBusy){e.preventDefault();fileInput.click();}});
removeFileButton.addEventListener('click',clearFile);
dropZone.addEventListener('dragover',(e)=>{e.preventDefault();if(!isBusy)dropZone.classList.add('dragging');});
dropZone.addEventListener('dragleave',(e)=>{if(!dropZone.contains(e.relatedTarget))dropZone.classList.remove('dragging');});
dropZone.addEventListener('drop',(e)=>{e.preventDefault();dropZone.classList.remove('dragging');if(!isBusy&&e.dataTransfer.files.length)selectFile(e.dataTransfer.files[0]);});
uploadButton.addEventListener('click',upload);
async function upload(){
  if(!selectedFile||isBusy)return;
  const file=selectedFile;
  setBusy(true);progressArea.hidden=true;
  setStatus('正在请求接收端接收...','waiting');
  let requestId;
  try{
    const res=await fetch('/request-upload',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({filename:file.name,size:file.size})});
    const data=await res.json();
    if(!res.ok)throw new Error(data.error||('HTTP '+res.status));
    requestId=data.file_id;
    setStatus('等待接收端确认，文件尚未开始传输...','waiting');
    for(let attempt=0;attempt<POLL_MAX_ATTEMPTS;attempt++){
      await new Promise(r=>setTimeout(r,POLL_INTERVAL_MS));
      const sr=await fetch('/request-upload/'+requestId);
      if(!sr.ok)throw new Error('无法获取接收端确认状态');
      const sd=await sr.json();
      if(sd.status==='rejected')throw new Error('接收端拒绝接收该文件');
      if(sd.status==='failed')throw new Error(sd.error||'文件接收失败');
      if(sd.status==='approved')break;
      if(attempt===POLL_MAX_ATTEMPTS-1)throw new Error('等待接收端确认超时');
    }
  }catch(e){setBusy(false);setStatus('无法开始上传：'+e.message,'error');return;}
  const fd=new FormData();
  fd.append('file',file);
  progressArea.hidden=false;uploadProgress.value=0;progressPercent.textContent='0%';
  setStatus('接收端已确认，正在上传...','uploading');
  uploadButton.textContent='正在上传...';
  const xhr=new XMLHttpRequest();
  xhr.open('POST','/upload/'+requestId);
  xhr.upload.onprogress=(e)=>{
    if(!e.lengthComputable)return;
    const p=Math.min(100,e.loaded/e.total*100);
    uploadProgress.value=p;
    progressPercent.textContent=p.toFixed(1)+'%';
    setStatus('正在上传 '+formatBytes(Math.min(e.loaded,file.size))+' / '+formatBytes(file.size),'uploading');
  };
  xhr.onload=()=>{
    if(xhr.status<200||xhr.status>=300){
      let msg='HTTP '+xhr.status;
      try{const d=JSON.parse(xhr.responseText);if(d&&d.error)msg=d.error;}catch(e){}
      setBusy(false);setStatus('上传失败：'+msg,'error');return;
    }
    uploadProgress.value=100;progressPercent.textContent='100%';
    progressArea.hidden=true;setBusy(false);uploadButton.disabled=true;uploadButton.textContent='上传完成';
    setStatus('已保存到接收端','success');
  };
  xhr.onerror=()=>{setBusy(false);setStatus('网络错误，上传失败','error');};
  xhr.onabort=()=>{setBusy(false);setStatus('上传已取消','error');};
  xhr.send(fd);
}
</script>
</body>
</html>
""";
}