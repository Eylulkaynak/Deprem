package com.deprem.jam;

import android.app.Activity;
import android.app.Dialog;
import android.net.Uri;
import android.view.ViewGroup;
import android.view.Window;
import android.view.WindowManager;
import android.webkit.WebResourceRequest;
import android.webkit.WebView;
import android.webkit.WebViewClient;
import com.unity3d.player.UnityPlayer;

// The jam bundle is a single offline HTML document, including fonts, code and sound.
public final class OfflineGame {
    private OfflineGame() {}

    public static void open(String receiver, String html) {
        Activity activity = UnityPlayer.currentActivity;
        activity.runOnUiThread(() -> {
            try {
                Dialog dialog = new Dialog(activity, android.R.style.Theme_Black_NoTitleBar_Fullscreen);
                Window window = dialog.getWindow();
                // Unity disables Android UI acceleration on its activity. The games draw into WebGL.
                window.addFlags(WindowManager.LayoutParams.FLAG_HARDWARE_ACCELERATED);
                WebView web = new WebView(activity);
                web.getSettings().setJavaScriptEnabled(true);
                web.getSettings().setDomStorageEnabled(true);
                web.getSettings().setAllowFileAccess(false);
                web.getSettings().setAllowContentAccess(false);
                web.getSettings().setBlockNetworkLoads(true);
                web.setWebViewClient(new WebViewClient() {
                    private boolean navigate(String url) {
                        Uri target = Uri.parse(url);
                        if ("deprem-jam".equals(target.getScheme()) && "close".equals(target.getHost())) {
                            dialog.dismiss();
                        }
                        return true;
                    }

                    @Override public boolean shouldOverrideUrlLoading(WebView view, String url) {
                        return navigate(url);
                    }

                    @Override public boolean shouldOverrideUrlLoading(WebView view, WebResourceRequest request) {
                        return navigate(request.getUrl().toString());
                    }
                });
                dialog.setContentView(web);
                dialog.setOnDismissListener(event -> {
                    web.stopLoading();
                    if (web.getParent() instanceof ViewGroup) {
                        ((ViewGroup) web.getParent()).removeView(web);
                    }
                    web.destroy();
                    UnityPlayer.UnitySendMessage(receiver, "OnJamPageClosed", "");
                });
                window.getDecorView().setSystemUiVisibility(activity.getWindow().getDecorView().getSystemUiVisibility());
                dialog.show();
                window.setLayout(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.MATCH_PARENT);
                web.loadDataWithBaseURL("https://jam.deprem.invalid/", html, "text/html", "UTF-8", null);
            } catch (RuntimeException failure) {
                UnityPlayer.UnitySendMessage(receiver, "OnJamPageClosed", "Oyun penceresi açılamadı.");
            }
        });
    }
}
