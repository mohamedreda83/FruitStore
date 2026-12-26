package com.alfkhany.store;

import android.Manifest;
import android.app.Activity;
import android.content.ActivityNotFoundException;
import android.content.Intent;
import android.content.pm.PackageManager;
import android.graphics.Bitmap;
import android.graphics.Color;
import android.graphics.Typeface;
import android.net.Uri;
import android.os.Bundle;
import android.view.Gravity;
import android.view.View;
import android.view.ViewGroup;
import android.view.WindowManager;
import android.webkit.CookieManager;
import android.webkit.GeolocationPermissions;
import android.webkit.RenderProcessGoneDetail;
import android.webkit.ValueCallback;
import android.webkit.WebChromeClient;
import android.webkit.WebResourceError;
import android.webkit.WebResourceRequest;
import android.webkit.WebResourceResponse;
import android.webkit.WebSettings;
import android.webkit.WebView;
import android.webkit.WebViewClient;
import android.widget.Button;
import android.widget.FrameLayout;
import android.widget.ImageView;
import android.widget.LinearLayout;
import android.widget.ProgressBar;
import android.widget.TextView;
import android.widget.Toast;

import java.io.IOException;
import java.io.InputStream;
import java.util.HashMap;
import java.util.Map;

/**
 * The shop's site as an app. The game's files are inside the app and are served under the site's own
 * address, so it opens without a connection and still shares the customer's sign-in when there is one.
 */
public class MainActivity extends Activity {
    private static final String HOST = "alfkhany.runasp.net";
    private static final String HOME = "https://" + HOST + "/";
    private static final String GAME = HOME + "game/index.html";
    private static final int PICK_FILE = 1, ASK_LOCATION = 2;

    private WebView web;
    private View offline;
    private ProgressBar progress;
    private boolean failed;
    private String lastUrl = HOME;
    private ValueCallback<Uri[]> fileCallback;
    private GeolocationPermissions.Callback locationCallback;
    private String locationOrigin;

    @Override
    protected void onCreate(Bundle saved) {
        super.onCreate(saved);
        FrameLayout root = new FrameLayout(this);
        web = new WebView(this);
        web.setBackgroundColor(Color.TRANSPARENT); // the logo stays visible until the first page is ready
        root.addView(web, fill());
        progress = new ProgressBar(this, null, android.R.attr.progressBarStyleHorizontal);
        progress.setVisibility(View.GONE);
        root.addView(progress, new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, dp(3), Gravity.TOP));
        offline = offlineScreen();
        offline.setVisibility(View.GONE);
        root.addView(offline, fill());
        setContentView(root);

        WebSettings s = web.getSettings();
        s.setJavaScriptEnabled(true);
        s.setDomStorageEnabled(true);
        s.setGeolocationEnabled(true);
        s.setMediaPlaybackRequiresUserGesture(false);
        s.setAllowFileAccess(false);
        s.setAllowContentAccess(false);
        s.setMixedContentMode(WebSettings.MIXED_CONTENT_NEVER_ALLOW);
        s.setUserAgentString(s.getUserAgentString() + " AlfkhanyApp/" + version());
        web.setWebViewClient(new Pages());
        web.setWebChromeClient(new Chrome());
        // Files, such as a newer version of this app, are the browser's job.
        web.setDownloadListener((url, agent, disposition, type, length) -> openOutside(Uri.parse(url)));

        if (saved == null || web.restoreState(saved) == null) load(startUrl(getIntent()));
    }

    @Override
    protected void onNewIntent(Intent intent) {
        super.onNewIntent(intent);
        setIntent(intent);
        if (Intent.ACTION_VIEW.equals(intent.getAction())) load(startUrl(intent));
    }

    private static String startUrl(Intent intent) {
        Uri link = Intent.ACTION_VIEW.equals(intent.getAction()) ? intent.getData() : null;
        return link != null && ours(link) ? link.toString() : HOME;
    }

    private void load(String url) {
        Uri u = Uri.parse(url);
        // The short /game address is a redirect on the server; go straight to the page so it works offline too.
        if (isGameAddress(u)) url = GAME + (u.getEncodedQuery() == null ? "" : "?" + u.getEncodedQuery());
        failed = false;
        web.loadUrl(url);
    }

    private static boolean ours(Uri u) {
        return "https".equalsIgnoreCase(u.getScheme()) && HOST.equalsIgnoreCase(u.getHost()) && u.getPort() == -1 && u.getUserInfo() == null;
    }

    private static boolean isGameAddress(Uri u) {
        String p = u.getPath();
        return ours(u) && p != null && (p.equalsIgnoreCase("/game") || p.equalsIgnoreCase("/game/"));
    }

    private static boolean inGame(String url) {
        return url != null && url.startsWith(HOME + "game/");
    }

    private void openOutside(Uri u) {
        String scheme = u.getScheme() == null ? "" : u.getScheme().toLowerCase();
        String action;
        switch (scheme) {
            case "http": case "https": case "geo": case "whatsapp": case "market": action = Intent.ACTION_VIEW; break;
            case "tel": action = Intent.ACTION_DIAL; break;
            case "mailto": action = Intent.ACTION_SENDTO; break;
            default: return; // intent:, file:, content: and the like have no business in a shop page
        }
        try {
            startActivity(new Intent(action, u).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK));
        } catch (ActivityNotFoundException e) {
            Toast.makeText(this, R.string.no_app, Toast.LENGTH_LONG).show();
        }
    }

    private long version() {
        try {
            return getPackageManager().getPackageInfo(getPackageName(), 0).versionCode;
        } catch (PackageManager.NameNotFoundException e) {
            return 0;
        }
    }

    // ── Pages ───────────────────────────────────────
    private class Pages extends WebViewClient {
        @Override
        public boolean shouldOverrideUrlLoading(WebView view, WebResourceRequest request) {
            Uri u = request.getUrl();
            if (isGameAddress(u)) { load(u.toString()); return true; }
            if (ours(u)) return false;
            if (request.isForMainFrame()) { openOutside(u); return true; }
            return false;
        }

        @Override
        public WebResourceResponse shouldInterceptRequest(WebView view, WebResourceRequest request) {
            Uri u = request.getUrl();
            if (!ours(u) || !"GET".equals(request.getMethod())) return null;
            return bundled(u.getPath());
        }

        @Override
        public void onPageStarted(WebView view, String url, Bitmap icon) {
            lastUrl = url;
            immersive(inGame(url));
        }

        @Override
        public void onPageCommitVisible(WebView view, String url) {
            if (failed) return;
            view.setBackgroundColor(Color.WHITE);
            offline.setVisibility(View.GONE);
        }

        @Override
        public void onReceivedError(WebView view, WebResourceRequest request, WebResourceError error) {
            if (!request.isForMainFrame()) return;
            failed = true;
            lastUrl = request.getUrl().toString();
            immersive(false);
            offline.setVisibility(View.VISIBLE);
        }

        @Override
        public boolean onRenderProcessGone(WebView view, RenderProcessGoneDetail detail) {
            // The page's process died, usually for lack of memory: start clean instead of crashing.
            ((ViewGroup) view.getParent()).removeView(view);
            view.destroy();
            web = null;
            recreate();
            return true;
        }
    }

    /** A file of the game that came with the app, or null to ask the server. */
    private WebResourceResponse bundled(String path) {
        String name;
        if (path == null) return null;
        if (path.startsWith("/game/")) name = path.substring(1);
        else if (path.equals("/icons/icon-192x192.png")) name = "game/icon.png";
        else return null;
        if (name.contains("..")) return null;
        try {
            InputStream file = getAssets().open(name);
            Map<String, String> headers = new HashMap<>();
            headers.put("Cache-Control", "no-cache");
            headers.put("X-Content-Type-Options", "nosniff");
            if (name.endsWith(".html"))
                headers.put("Content-Security-Policy", "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob:; object-src 'none'; base-uri 'self'; frame-ancestors 'none'");
            boolean text = name.endsWith(".html") || name.endsWith(".js") || name.endsWith(".css") || name.endsWith(".svg");
            return new WebResourceResponse(type(name), text ? "utf-8" : null, 200, "OK", headers, file);
        } catch (IOException e) {
            return null;
        }
    }

    private static String type(String name) {
        switch (name.substring(name.lastIndexOf('.') + 1)) {
            case "html": return "text/html";
            case "js": return "text/javascript";
            case "css": return "text/css";
            case "svg": return "image/svg+xml";
            case "webp": return "image/webp";
            case "png": return "image/png";
            case "jpg": return "image/jpeg";
            case "woff2": return "font/woff2";
            default: return "text/plain";
        }
    }

    // ── Photos and location ─────────────────────────
    private class Chrome extends WebChromeClient {
        @Override
        public void onProgressChanged(WebView view, int value) {
            progress.setProgress(value);
            progress.setVisibility(value < 100 && !inGame(view.getUrl()) ? View.VISIBLE : View.GONE);
        }

        @Override
        public boolean onShowFileChooser(WebView view, ValueCallback<Uri[]> callback, FileChooserParams params) {
            if (fileCallback != null) fileCallback.onReceiveValue(null);
            fileCallback = callback;
            try {
                startActivityForResult(params.createIntent(), PICK_FILE);
            } catch (ActivityNotFoundException e) {
                fileCallback = null;
                Toast.makeText(MainActivity.this, R.string.no_app, Toast.LENGTH_LONG).show();
                return false;
            }
            return true;
        }

        @Override
        public void onGeolocationPermissionsShowPrompt(String origin, GeolocationPermissions.Callback callback) {
            if (!ours(Uri.parse(origin))) { callback.invoke(origin, false, false); return; }
            if (hasLocation()) { callback.invoke(origin, true, false); return; }
            locationOrigin = origin;
            locationCallback = callback;
            requestPermissions(new String[]{Manifest.permission.ACCESS_FINE_LOCATION, Manifest.permission.ACCESS_COARSE_LOCATION}, ASK_LOCATION);
        }
    }

    private boolean hasLocation() {
        return checkSelfPermission(Manifest.permission.ACCESS_COARSE_LOCATION) == PackageManager.PERMISSION_GRANTED
            || checkSelfPermission(Manifest.permission.ACCESS_FINE_LOCATION) == PackageManager.PERMISSION_GRANTED;
    }

    @Override
    public void onRequestPermissionsResult(int code, String[] permissions, int[] results) {
        super.onRequestPermissionsResult(code, permissions, results);
        if (code != ASK_LOCATION || locationCallback == null) return;
        locationCallback.invoke(locationOrigin, hasLocation(), false);
        locationCallback = null;
    }

    @Override
    protected void onActivityResult(int code, int result, Intent data) {
        super.onActivityResult(code, result, data);
        if (code != PICK_FILE || fileCallback == null) return;
        fileCallback.onReceiveValue(WebChromeClient.FileChooserParams.parseResult(result, data));
        fileCallback = null;
    }

    // ── Screen ──────────────────────────────────────
    /** The game takes the whole screen and keeps it on. */
    @SuppressWarnings("deprecation")
    private void immersive(boolean on) {
        View decor = getWindow().getDecorView();
        decor.setSystemUiVisibility(on
            ? View.SYSTEM_UI_FLAG_IMMERSIVE_STICKY | View.SYSTEM_UI_FLAG_FULLSCREEN | View.SYSTEM_UI_FLAG_HIDE_NAVIGATION
                | View.SYSTEM_UI_FLAG_LAYOUT_FULLSCREEN | View.SYSTEM_UI_FLAG_LAYOUT_HIDE_NAVIGATION | View.SYSTEM_UI_FLAG_LAYOUT_STABLE
            : View.SYSTEM_UI_FLAG_LIGHT_STATUS_BAR);
        if (on) getWindow().addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
        else getWindow().clearFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
    }

    @Override
    public void onWindowFocusChanged(boolean focused) {
        super.onWindowFocusChanged(focused);
        if (focused && web != null && !failed && inGame(web.getUrl())) immersive(true); // dialogs bring the bars back
    }

    @Override
    @SuppressWarnings("deprecation")
    public void onBackPressed() {
        if (offline.getVisibility() == View.VISIBLE) { finish(); return; }
        if (web != null && inGame(web.getUrl())) {
            // The game closes its own panels first, and says when there is nothing left to close.
            web.evaluateJavascript("window.gameBack ? gameBack() : false", used -> { if (!"true".equals(used)) leave(); });
            return;
        }
        leave();
    }

    private void leave() {
        if (web != null && web.canGoBack()) web.goBack();
        else if (web != null && inGame(web.getUrl())) load(HOME);
        else finish();
    }

    private View offlineScreen() {
        LinearLayout box = new LinearLayout(this);
        box.setOrientation(LinearLayout.VERTICAL);
        box.setGravity(Gravity.CENTER);
        box.setBackgroundColor(Color.WHITE);
        box.setClickable(true);
        box.setPadding(dp(28), dp(28), dp(28), dp(28));
        ImageView logo = new ImageView(this);
        logo.setImageResource(R.drawable.logo);
        box.addView(logo, new LinearLayout.LayoutParams(dp(150), dp(150)));
        box.addView(text(R.string.offline_title, 24, true), row(0));
        box.addView(text(R.string.offline_text, 17, false), row(8));
        box.addView(button(R.string.offline_play, R.drawable.button, Color.WHITE, v -> load(GAME)), row(28));
        box.addView(button(R.string.offline_retry, R.drawable.button_soft, getColor(R.color.ink), v -> load(lastUrl)), row(12));
        return box;
    }

    private TextView text(int id, int size, boolean bold) {
        TextView t = new TextView(this);
        t.setText(id);
        t.setTextSize(size);
        t.setTextColor(getColor(R.color.ink));
        t.setGravity(Gravity.CENTER);
        if (bold) t.setTypeface(Typeface.DEFAULT_BOLD);
        return t;
    }

    private Button button(int id, int background, int color, View.OnClickListener click) {
        Button b = new Button(this);
        b.setText(id);
        b.setTextSize(18);
        b.setTextColor(color);
        b.setTypeface(Typeface.DEFAULT_BOLD);
        b.setBackgroundResource(background);
        b.setStateListAnimator(null);
        b.setMinHeight(dp(56));
        b.setOnClickListener(click);
        return b;
    }

    private LinearLayout.LayoutParams row(int top) {
        LinearLayout.LayoutParams p = new LinearLayout.LayoutParams(Math.min(dp(340), getResources().getDisplayMetrics().widthPixels - dp(56)), ViewGroup.LayoutParams.WRAP_CONTENT);
        p.topMargin = dp(top);
        return p;
    }

    private static FrameLayout.LayoutParams fill() {
        return new FrameLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.MATCH_PARENT);
    }

    private int dp(int n) {
        return Math.round(n * getResources().getDisplayMetrics().density);
    }

    // ── Life of the screen ──────────────────────────
    @Override
    protected void onSaveInstanceState(Bundle out) {
        super.onSaveInstanceState(out);
        if (web != null) web.saveState(out);
    }

    @Override
    protected void onPause() {
        super.onPause();
        if (web != null) web.onPause(); // the game pauses and its sound stops
        CookieManager.getInstance().flush();
    }

    @Override
    protected void onResume() {
        super.onResume();
        if (web != null) web.onResume();
    }

    @Override
    protected void onDestroy() {
        if (web != null) {
            ((ViewGroup) web.getParent()).removeView(web);
            web.destroy();
            web = null;
        }
        super.onDestroy();
    }
}
