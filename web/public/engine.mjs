import {parseMetadata, writeMetadata} from './vendor/exiftool.js';

const formats = new Map(Object.entries({
  'image/jpeg':'jpg', 'image/png':'png', 'image/apng':'png', 'image/webp':'webp',
  'image/heif':'heif', 'image/heic':'heic', 'image/avif':'avif'
}));
const groups = ['JUMBF','XMP','EXIF','IPTC','Photoshop'];
const readArgs = ['-j','-G0:1','-a','-n','-s','-api','ImageHashType=SHA256','-ImageDataHash','-MIMEType',
  '-Warning','-Error','-Comment', ...[...groups,'MPF','Keys','ItemList'].map(g=>'-'+g+':all')];
const displayTags = ['ExifIFD:ColorSpace','IFD0:XResolution','IFD0:YResolution','IFD0:ResolutionUnit',
  'IFD0:YCbCrPositioning','IFD0:WhitePoint','IFD0:PrimaryChromaticities','IFD0:ReferenceBlackWhite','InteropIFD:InteropIndex'];
const isPng = mime => mime === 'image/png' || mime === 'image/apng';
function checked(result) {
  if (!result.success) throw new Error(result.error || 'The image could not be processed.');
  return result.data;
}
function pngText(data, strip) {
  const view=new DataView(data.buffer,data.byteOffset,data.byteLength);
  const parts=[]; let pos=8, start=0, count=0;
  while (pos+12<=data.length) {
    const next=pos+12+view.getUint32(pos);
    if (next>data.length) break;
    const kind=String.fromCharCode(...data.subarray(pos+4,pos+8));
    if (['tEXt','zTXt','iTXt'].includes(kind)) {
      count++;
      if (strip) { parts.push(data.subarray(start,pos)); start=next; }
    }
    pos=next;
    if (kind==='IEND' && pos===data.length) {
      if (strip) parts.push(data.subarray(start));
      return {count, parts};
    }
  }
  throw new Error('The PNG is incomplete or contains unexpected trailing data.');
}
function normalize(file) {
  // Only a fixed synthetic filename is passed to the engine. Display names stay in the UI.
  return new File([file],'photo.bin',{type:file.type});
}
export async function inspect(file) {
  const fields=JSON.parse(checked(await parseMetadata(normalize(file),{args:readArgs})))[0];
  const keys=Object.keys(fields);
  const warning=keys.find(k=>/:(Warning|Error)$/.test(k));
  if (warning) throw new Error(String(fields[warning]));
  const mime=fields['File:MIMEType'];
  if (!formats.has(mime)) throw new Error('Choose a JPEG, PNG, WebP, AVIF or HEIC image.');
  const found=groups.filter(g=>keys.some(k=>k.startsWith(g+':'))).map(g=>g==='JUMBF'?'C2PA / JUMBF':g);
  if (keys.some(k=>k.endsWith(':Comment'))) found.push('Comment');
  if (keys.some(k=>/^QuickTime:(Keys|ItemList):/.test(k))) found.push('Media tags');
  if (isPng(mime) && pngText(new Uint8Array(await file.arrayBuffer()),false).count) found.push('PNG text');
  return {fields,mime,ext:formats.get(mime),found,hash:fields['File:ImageDataHash'],
    orientation:Number(fields['EXIF:IFD0:Orientation'] ?? fields['XMP:XMP-tiff:Orientation'] ?? 1)};
}
export async function clean(file, before, mode) {
  if (!/^[a-f\d]{64}$/i.test(before.hash||'')) throw new Error('This image layout cannot be verified losslessly.');
  if (Object.keys(before.fields).some(k=>/^MPF:|gainmap|^XMP:XMP-GContainer:/i.test(k)))
    throw new Error('Linked images or HDR gain maps require their original metadata.');
  const args=['-XMP:all=','-JUMBF:all=','-IPTC:all=','-Photoshop:all=','-Comment=','-Keys:all=','-ItemList:all='];
  if (mode!=='keep') {
    args.push('-EXIF:all=');
    for (const tag of displayTags) if (before.fields['EXIF:'+tag]!==undefined)
      args.push('-'+tag+'#='+before.fields['EXIF:'+tag]);
  }
  if (before.orientation!==1) args.push('-IFD0:Orientation#='+before.orientation);
  if (mode==='placeholder' && before.mime==='image/jpeg') args.push('-IFD0:Make=Placeholder','-IFD0:Model=Generic Camera');
  const input=new File([file],'photo.'+before.ext,{type:before.mime});
  const raw=new Uint8Array(checked(await writeMetadata(input,{}, {args})));
  const parts=isPng(before.mime)?pngText(raw,true).parts:[raw];
  const result=new File(parts,input.name,{type:before.mime});
  const after=await inspect(result);
  if (before.hash!==after.hash || before.mime!==after.mime || before.orientation!==after.orientation)
    throw new Error('Lossless verification failed.');
  if (after.found.some(g=>g!=='EXIF') || (mode!=='keep' && Object.keys(after.fields).some(k=>/^EXIF:GPS:|:Artist$|:UserComment$/.test(k))))
    throw new Error('Some target metadata remains in this image.');
  return result;
}
