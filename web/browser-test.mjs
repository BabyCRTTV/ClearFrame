import {chromium} from 'playwright-core';
import assert from 'node:assert/strict';
import {readFile} from 'node:fs/promises';
import {fileURLToPath} from 'node:url';
import {unzipSync} from 'fflate';
const url=process.argv[2];
const browser=await chromium.launch({channel:'chrome',headless:true,args:['--no-sandbox']});
try {
  const page=await browser.newPage({viewport:{width:360,height:800}});
  const errors=[];
  page.on('pageerror',e=>errors.push(e.message));
  await page.goto(url,{waitUntil:'domcontentloaded'});
  assert.equal(await page.title(),'ClearFrame · Photo metadata cleaner');
  assert(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth));
  const fixture=name=>fileURLToPath(new URL('../tests/fixtures/'+name,import.meta.url));
  await page.locator('#files').setInputFiles([fixture('photo.jpg'),fixture('photo.png')]);
  await page.waitForFunction(()=>!document.querySelector('#save').disabled,null,{timeout:120000});
  assert((await page.locator('#queue').innerText()).includes('C2PA'));
  const done=page.waitForEvent('download',{timeout:120000});await page.getByRole('button',{name:'Save clean copies'}).click();
  const dl=await done, zipped=unzipSync(await readFile(await dl.path()));
  for(const ext of ['jpg','png']) {
    const expected=await readFile(new URL('../build/web-test/photo.'+ext,import.meta.url));
    assert.deepEqual(Buffer.from(zipped['photo-clean.'+ext]),expected);
  }
  await page.setViewportSize({width:1100,height:850});
  assert(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth));
  assert.deepEqual(errors,[]);
  console.log('Phone and desktop layouts, inspection, batch download and output bytes verified on '+url);
} finally {await browser.close()}
