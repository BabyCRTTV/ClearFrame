const byId=id=>document.getElementById(id);
const files=byId('files'), queue=byId('queue'), camera=byId('camera'), status=byId('status');
const native=window.ClearFrameStorage;
if(native) document.body.classList.add('native');
let rows=[], busy=false, downloadURL=null, worker=null;
const modeHints={
  remove:'Removes GPS, camera identity, and timestamps. Keeps display orientation and color.',
  keep:'Keeps original camera fields, including any GPS coordinates. Other target metadata is removed.',
  placeholder:'Adds generic camera details to JPEG copies. Other formats use the private-field removal setting.'
};
function controls(value) {
  busy=value;
  byId('add').disabled=camera.disabled=value;
  byId('clear').disabled=value || !rows.length;
  byId('save').disabled=value || !rows.some(r=>r.meta);
}
function clearDownload() {
  if(downloadURL) URL.revokeObjectURL(downloadURL);
  downloadURL=null;
  byId('result').replaceChildren();
}
function render(row) {
  row.el.replaceChildren();
  const details=document.createElement('details'), title=document.createElement('summary'), info=document.createElement('p');
  title.textContent=row.file.name; info.textContent=row.message;
  if(row.error) info.className='err';
  details.append(title);
  if(row.meta) {
    const fields=document.createElement('pre');
    fields.textContent=Object.entries(row.meta.fields)
      .filter(([k])=>/^(EXIF|XMP|JUMBF|IPTC|Photoshop):/.test(k))
      .slice(0,70).map(([k,v])=>k+'  '+String(v).slice(0,600)).join('\n') || 'No descriptive fields to show.';
    details.append(fields);
  }
  row.el.append(details,info);
}
function work(data) {
  // The caller serializes requests so the WASM interpreter serves one photo at a time.
  return new Promise((resolve,reject)=>{
    if(!worker) worker=new Worker(new URL('./worker.mjs',import.meta.url),{type:'module'});
    const reset=()=>{worker.terminate();worker=null};
    const timeout=setTimeout(()=>{reset();reject(new Error('Processing timed out. Try a smaller batch.'));},180000);
    worker.onmessage=({data})=>{clearTimeout(timeout);if(data.error) reject(new Error(data.error));else resolve(data.result)};
    worker.onerror=()=>{clearTimeout(timeout);reset();reject(new Error('The photo engine could not start. Update your browser or Android System WebView and try again.'))};
    worker.postMessage(data);
  });
}
async function addFiles(list) {
  if(busy || !list.length) return;
  controls(true);clearDownload();let inspected=0,failed=0;
  try {
    for(const file of list) {
      const row={file,el:document.createElement('li'),message:'Inspecting…'};
      rows.push(row);queue.append(row.el);render(row);
      status.textContent='Inspecting '+file.name+'…';
      try {
        row.meta=await work({file});
        row.message=row.meta.found.join(' · ') || 'No target metadata found';
        inspected++;
      } catch(e) {row.error=true;row.message=e.message;failed++}
      render(row);
    }
    status.textContent=inspected+' inspected'+(failed?' · '+failed+' skipped':'')+'. Select a photo name for details.';
  } finally {files.value='';controls(false)}
}
function outputName(row,names) {
  const ext=row.meta.ext, stem=(row.file.name.replace(/\.[^.]+$/,'').replace(/[\\/:*?"<>|\x00-\x1f]/g,'_') || 'photo').slice(0,100);
  let i=1,name;
  do {name=stem+'-clean'+(i===1?'':'-'+i)+'.'+ext;i++} while(names.has(name.toLowerCase()));
  names.add(name.toLowerCase());return name;
}
async function saveNative(blob,name) {
  let message=native.begin(name,blob.type,blob.size);
  if(message) throw new Error(message);
  try {
    for(let offset=0;offset<blob.size;offset+=32768) {
      const bytes=new Uint8Array(await blob.slice(offset,offset+32768).arrayBuffer());
      message=native.append(btoa(String.fromCharCode(...bytes)));
      if(message) throw new Error(message);
    }
    message=native.finish();
    if(message) throw new Error(message);
  } catch(e) {native.cancel();throw e}
}
function download(blob,name) {
  downloadURL=URL.createObjectURL(blob);
  const a=document.createElement('a'); a.href=downloadURL;a.download=name;a.className='resultlink';
  a.textContent='Download '+name;byId('result').append(a);a.click();
}
async function save() {
  if(busy) return;
  controls(true);clearDownload();
  const names=new Set(), results=[];
  let count=0,failed=0;
  try {
    for(const row of rows.filter(r=>r.meta)) {
      status.textContent='Cleaning '+row.file.name+'…';
      try {
        const blob=await work({file:row.file,before:row.meta,mode:camera.value});
        const name=outputName(row,names);
        if(native) await saveNative(blob,name); else results.push({name,blob});
        row.error=false;row.message='Verified · '+name;count++;
      } catch(e) {row.error=true;row.message=e.message;failed++}
      render(row);
    }
    if(results.length===1) download(results[0].blob,results[0].name);
    if(results.length>1) {
      const {zipSync}=await import('./vendor/zip.js'), entries=Object.create(null);
      for(const {name,blob} of results) entries[name]=new Uint8Array(await blob.arrayBuffer());
      download(new Blob([zipSync(entries,{level:0})],{type:'application/zip'}),'ClearFrame-photos.zip');
    }
    status.textContent=count+(native?' saved to Downloads/ClearFrame':' verified for download')+(failed?' · '+failed+' skipped':'')+'.';
  } catch(e) {status.textContent='Could not finish the export. '+e.message}
  finally {controls(false)}
}
byId('add').onclick=()=>files.click();
files.onchange=()=>addFiles(Array.from(files.files));
byId('save').onclick=save;
byId('clear').onclick=()=>{rows=[];queue.replaceChildren();clearDownload();if(worker){worker.terminate();worker=null}controls(false);status.textContent='Ready to add photos.'};
camera.onchange=()=>{byId('modehint').textContent=modeHints[camera.value];clearDownload()};
const drop=byId('drop');
drop.ondragover=e=>{e.preventDefault();if(!busy) drop.classList.add('active')};
drop.ondragleave=()=>drop.classList.remove('active');
drop.ondrop=e=>{e.preventDefault();drop.classList.remove('active');addFiles(Array.from(e.dataTransfer.files))};
