package com.eightbittrade.clearframe;

import android.app.Activity;
import android.content.ContentValues;
import android.content.Intent;
import android.net.Uri;
import android.os.Bundle;
import android.os.Environment;
import android.provider.MediaStore;
import android.util.Base64;
import android.view.View;
import android.webkit.*;
import android.widget.FrameLayout;
import java.io.*;
import java.util.ArrayList;
import java.util.Collections;
import java.util.Locale;

public final class MainActivity extends Activity {
    private static final String HOST = "appassets.androidplatform.net";
    private static final int PICK = 12;
    private WebView web;
    private ValueCallback<Uri[]> selection;
    private Storage storage;

    @Override public void onCreate(Bundle state) {
        super.onCreate(state);
        getWindow().setStatusBarColor(0xfff7f9f5);
        getWindow().setNavigationBarColor(0xfff7f9f5);
        getWindow().getDecorView().setSystemUiVisibility(View.SYSTEM_UI_FLAG_LIGHT_STATUS_BAR | View.SYSTEM_UI_FLAG_LIGHT_NAVIGATION_BAR);
        FrameLayout frame = new FrameLayout(this);
        frame.setFitsSystemWindows(true);
        web = new WebView(this);
        frame.addView(web);
        setContentView(frame);
        WebSettings settings = web.getSettings();
        settings.setJavaScriptEnabled(true);
        settings.setAllowFileAccess(false);
        settings.setAllowContentAccess(false);
        settings.setMixedContentMode(WebSettings.MIXED_CONTENT_NEVER_ALLOW);
        storage = new Storage();
        web.addJavascriptInterface(storage, "ClearFrameStorage");
        web.setWebViewClient(new WebViewClient() {
            @Override public boolean shouldOverrideUrlLoading(WebView view, WebResourceRequest req) {
                return true; // The app only displays its own packaged document.
            }
            @Override public WebResourceResponse shouldInterceptRequest(WebView view, WebResourceRequest req) {
                Uri url=req.getUrl();
                String path=url.getPath();
                if ("https".equals(url.getScheme()) && HOST.equals(url.getHost()) && "GET".equals(req.getMethod())
                    && path!=null && path.matches("/(?:vendor/)?[a-zA-Z0-9_.-]+")) {
                    try {
                        String mime="application/octet-stream";
                        if(path.endsWith(".html")) mime="text/html";
                        else if(path.endsWith(".js") || path.endsWith(".mjs")) mime="text/javascript";
                        else if(path.endsWith(".css")) mime="text/css";
                        else if(path.endsWith(".wasm")) mime="application/wasm";
                        else if(path.endsWith(".png")) mime="image/png";
                        else if(path.endsWith(".ico")) mime="image/x-icon";
                        return new WebResourceResponse(mime, mime.startsWith("text/")?"UTF-8":null,200,"OK",
                            Collections.singletonMap("X-Content-Type-Options","nosniff"),getAssets().open(path.substring(1)));
                    } catch(IOException ignored) { }
                }
                return new WebResourceResponse("text/plain","UTF-8",404,"Not found",Collections.emptyMap(),new ByteArrayInputStream(new byte[0]));
            }
        });
        web.setWebChromeClient(new WebChromeClient() {
            @Override public boolean onShowFileChooser(WebView view,ValueCallback<Uri[]> cb,FileChooserParams params) {
                if(selection!=null) selection.onReceiveValue(null);
                selection=cb;
                Intent intent=new Intent(Intent.ACTION_OPEN_DOCUMENT);
                intent.addCategory(Intent.CATEGORY_OPENABLE);
                intent.setType("image/*");
                intent.putExtra(Intent.EXTRA_ALLOW_MULTIPLE,true);
                try {startActivityForResult(intent,PICK);}
                catch(android.content.ActivityNotFoundException e) {selection.onReceiveValue(null);selection=null;}
                return true;
            }
        });
        web.loadUrl("https://"+HOST+"/index.html");
    }
    @Override protected void onActivityResult(int request,int result,Intent data) {
        super.onActivityResult(request,result,data);
        if(request!=PICK || selection==null) return;
        ArrayList<Uri> picked=new ArrayList<>();
        if(result==RESULT_OK && data!=null) {
            if(data.getClipData()!=null) {
                for(int i=0;i<data.getClipData().getItemCount();i++) addUri(picked,data.getClipData().getItemAt(i).getUri());
            } else addUri(picked,data.getData());
        }
        selection.onReceiveValue(picked.isEmpty()?null:picked.toArray(new Uri[0]));
        selection=null;
    }
    private void addUri(ArrayList<Uri> picked,Uri uri) {
        if(uri!=null && "content".equals(uri.getScheme()) && !picked.contains(uri)) picked.add(uri);
    }
    @Override protected void onDestroy() {
        if(selection!=null) selection.onReceiveValue(null);
        storage.cancel();
        web.removeJavascriptInterface("ClearFrameStorage"); web.destroy();
        super.onDestroy();
    }
    public final class Storage {
        private Uri uri;
        private OutputStream output;
        private long expected, written;
        @JavascriptInterface public synchronized String begin(String name,String mime,long size) {
            cancel();
            if(name==null || name.length()>180 || name.contains("/") || name.contains("\\") || size<=0 ||
               !name.toLowerCase(Locale.ROOT).matches(".+\\.(jpg|png|webp|avif|heic|heif)") ||
               !mime.matches("image/(jpeg|png|apng|webp|avif|heic|heif)")) return "Invalid output file.";
            try {
                ContentValues v=new ContentValues();
                v.put(MediaStore.Downloads.DISPLAY_NAME,name);
                v.put(MediaStore.Downloads.MIME_TYPE,mime.equals("image/apng")?"image/png":mime);
                v.put(MediaStore.Downloads.RELATIVE_PATH,Environment.DIRECTORY_DOWNLOADS+"/ClearFrame");
                v.put(MediaStore.Downloads.IS_PENDING,1);
                uri=getContentResolver().insert(MediaStore.Downloads.EXTERNAL_CONTENT_URI,v);
                if(uri==null) throw new IOException();
                output=getContentResolver().openOutputStream(uri,"w");
                if(output==null) throw new IOException();
                expected=size; written=0;
                return "";
            } catch(Exception e) {cancel();return "Could not create a copy in Downloads.";}
        }
        @JavascriptInterface public synchronized String append(String encoded) {
            try {
                if(output==null || encoded.length()>44000) throw new IOException();
                byte[] b=Base64.decode(encoded,Base64.NO_WRAP);
                if(written+b.length>expected) throw new IOException();
                output.write(b); written+=b.length;return "";
            } catch(Exception e) {cancel();return "Could not write the clean copy.";}
        }
        @JavascriptInterface public synchronized String finish() {
            try {
                if(output==null || written!=expected) throw new IOException();
                output.close(); output=null;
                ContentValues v=new ContentValues();v.put(MediaStore.Downloads.IS_PENDING,0);
                if(getContentResolver().update(uri,v,null,null)!=1) throw new IOException();
                uri=null;return "";
            } catch(Exception e) {cancel();return "The copy was incomplete and could not be saved.";}
        }
        @JavascriptInterface public synchronized void cancel() {
            if(output!=null) try {output.close();}catch(IOException ignored){}
            output=null;
            if(uri!=null) try {getContentResolver().delete(uri,null,null);}catch(RuntimeException ignored){}
            uri=null;
        }
    }
}
