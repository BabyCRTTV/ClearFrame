import {readFile,readdir,mkdir,writeFile} from 'node:fs/promises';
import assert from 'node:assert/strict';
import {inspect,clean} from '../build/web/engine.mjs';
const fixtures=new URL('../tests/fixtures/',import.meta.url);
const dest=new URL('../build/web-test/',import.meta.url);
await mkdir(dest,{recursive:true});
for(const name of await readdir(fixtures)) {
  const input=new File([await readFile(new URL(name,fixtures))],name);
  const before=await inspect(input);
  assert(before.found.includes('XMP'),name);
  if(name==='photo.png') assert(before.found.includes('C2PA / JUMBF'));
  for(const mode of name==='photo.jpg'?['keep','placeholder','remove']:['remove']) {
    const output=await clean(input,before,mode);
    const after=await inspect(output);
    assert.equal(before.hash,after.hash,name);
    if(mode==='keep') assert.equal(after.fields['EXIF:IFD0:Artist'],'Fixture private artist');
    if(mode==='placeholder') assert.equal(after.fields['EXIF:IFD0:Model'],'Generic Camera');
    if(mode==='remove') await writeFile(new URL(name,dest),new Uint8Array(await output.arrayBuffer()));
  }
  console.log('Verified',name);
}
await assert.rejects(inspect(new File(['broken'],'broken.jpg')));
