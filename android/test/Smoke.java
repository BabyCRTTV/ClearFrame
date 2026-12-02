package com.eightbittrade.clearframe.test;

import android.app.*;
import android.content.Intent;
import android.os.Bundle;
import android.util.Base64;
import android.view.*;
import android.webkit.WebView;
import java.util.concurrent.*;
import java.io.*;

public final class Smoke extends Instrumentation {
    private WebView web;
    @Override public void onCreate(Bundle args) { super.onCreate(args); start(); }
    private WebView find(View v) {
        if(v instanceof WebView) return (WebView)v;
        if(v instanceof ViewGroup) {
            ViewGroup g=(ViewGroup)v;
            for(int i=0;i<g.getChildCount();i++){WebView child=find(g.getChildAt(i));if(child!=null)return child;}
        }
        return null;
    }
    private String js(String code)throws Exception {
        CompletableFuture<String> f=new CompletableFuture<>();
        runOnMainSync(()->web.evaluateJavascript(code,f::complete));
        return f.get(20,TimeUnit.SECONDS);
    }
    private void await(String code)throws Exception {
        for(int i=0;i<180;i++) {
            if("true".equals(js(code)))return;
            String msg=js("document.querySelector('.err')?.textContent || ''");
            if(msg.length()>2)throw new Exception(msg);
            Thread.sleep(500);
        }
        throw new Exception("Timeout waiting for "+code+"; window "+js("document.body.innerText"));
    }
    @Override public void onStart() {
        Bundle result=new Bundle();
        try {
            Intent open=new Intent().setClassName("com.eightbittrade.clearframe","com.eightbittrade.clearframe.MainActivity");
            open.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK);
            Activity a=startActivitySync(open);
            runOnMainSync(()->web=find(a.getWindow().getDecorView()));
            await("!!document.getElementById('add')?.onclick");
            for(String filename:new String[]{"photo.jpg","photo.heic"}) {
                ByteArrayOutputStream bytes=new ByteArrayOutputStream();
                try(InputStream input=getContext().getAssets().open(filename)){
                    byte[] buf=new byte[4096];int n;
                    while((n=input.read(buf))!=-1)bytes.write(buf,0,n);
                }
                String encoded=Base64.encodeToString(bytes.toByteArray(),Base64.NO_WRAP);
                js("(()=>{const f=document.getElementById('files'), d=new DataTransfer(); d.items.add(new File([Uint8Array.from(atob('"+encoded+"'),c=>c.charCodeAt(0))],'"+filename+"')); f.files=d.files;f.dispatchEvent(new Event('change'));})()");
                await("!document.getElementById('save').disabled");
                js("document.getElementById('save').click()");
                await("document.getElementById('status').textContent.includes('1 saved to Downloads/ClearFrame')");
                js("document.getElementById('clear').click()");
            }
            result.putString("stream","ClearFrame Android inspection and MediaStore exports passed.");
            finish(Activity.RESULT_OK,result);
        }catch(Throwable t){
            result.putString("stream",android.util.Log.getStackTraceString(t));finish(Activity.RESULT_CANCELED,result);
        }
    }
}
