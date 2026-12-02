"""Exercise the signed public APK with Android's file picker and the real Downloads collection."""
import re
import subprocess
import time
import xml.etree.ElementTree as ET
from pathlib import Path

def adb(*args, check=True):
    return subprocess.run(['adb',*args],check=check,capture_output=True,text=True).stdout

def snapshot():
    adb('shell','uiautomator','dump','/data/local/tmp/clearframe-window.xml',check=False)
    try:
        return ET.fromstring(adb('shell','cat','/data/local/tmp/clearframe-window.xml',check=False))
    except ET.ParseError:
        return ET.Element('empty')

def locate(tree, labels):
    for node in tree.iter('node'):
        for attr in ('text','content-desc','resource-id'):
            value=node.get(attr,'').lower()
            if any(value == label or value.endswith('/'+label) or value.startswith(label+', ') for label in labels):
                return node
    return None

def describe(tree):
    return [(n.get('text'), n.get('content-desc'), n.get('resource-id')) for n in tree.iter('node') if n.get('text') or n.get('content-desc')]

def tap(labels, scroll=False, limit=12):
    last=None
    for attempt in range(limit):
        last=snapshot()
        n=locate(last,labels)
        if n is not None:
            bounds=list(map(int,re.findall(r'\d+',n.get('bounds',''))))
            if len(bounds)==4 and bounds[2]>bounds[0] and bounds[3]>bounds[1] and n.get('enabled')=='true':
                adb('shell','input','tap',str((bounds[0]+bounds[2])//2),str((bounds[1]+bounds[3])//2))
                return
        if scroll and attempt>2:
            dims=list(map(int,re.findall(r'\d+',adb('shell','wm','size'))))[-2:]
            w,h=dims
            adb('shell','input','swipe',str(w//2),str(h*3//4),str(w//2),str(h//3),'300')
        time.sleep(.5)
    raise RuntimeError('Missing control '+str(labels)+'; '+str(describe(last)))

adb('shell','wm','size','1080x1920')
adb('shell','wm','density','320')
adb('install','-r','ClearFrame-Android.apk')
adb('shell','svc','wifi','disable')
adb('shell','svc','data','disable')
source='cf-picker-test.jpg'
remote='/sdcard/Download/'+source
adb('push','tests/fixtures/photo.jpg',remote)
adb('shell','am','broadcast','-a','android.intent.action.MEDIA_SCANNER_SCAN_FILE','-d','file://'+remote)
adb('shell','am','start','-n','com.eightbittrade.clearframe/.MainActivity')
tap(['add photos','add'],scroll=True,limit=22)
# DocumentsUI populates Recents asynchronously on a freshly booted emulator.
try:
    tap([source,'cf-picker-test'],limit=8)
except RuntimeError:
    tap(['show roots','show navigation drawer','open navigation drawer','roots_toolbar'])
    tap(['downloads'])
    tap([source,'cf-picker-test'])
tree=snapshot()
if locate(tree,['open','select']) is not None and 'documentsui' in ET.tostring(tree,encoding='unicode'):
    tap(['open','select'])
tap(['save clean copies','save'],scroll=True,limit=32)
output='/sdcard/Download/ClearFrame/cf-picker-test-clean.jpg'
for attempt in range(100):
    if adb('shell','ls',output,check=False).strip()==output:
        break
    time.sleep(1)
else:
    raise RuntimeError('No exported image. '+str(describe(snapshot())))
adb('pull',output,'device-clean.jpg')
assert Path('device-clean.jpg').read_bytes()==Path('build/web-test/photo.jpg').read_bytes(), 'Device and verified browser outputs differ'
print('Signed APK installed; native picker and offline export verified byte-for-byte.')
