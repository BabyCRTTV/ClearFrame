import {inspect,clean} from './engine.mjs';
self.onmessage=async ({data})=>{
  try {
    const result=data.mode ? await clean(data.file,data.before,data.mode) : await inspect(data.file);
    self.postMessage({result});
  } catch (e) { self.postMessage({error:e.message || 'Unable to process this file.'}); }
};
