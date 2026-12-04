package com.awakenfit.app;

import android.content.ActivityNotFoundException;
import android.content.Intent;
import android.net.Uri;
import android.provider.Settings;

import androidx.core.content.FileProvider;

import com.getcapacitor.JSObject;
import com.getcapacitor.Plugin;
import com.getcapacitor.PluginCall;
import com.getcapacitor.PluginMethod;
import com.getcapacitor.annotation.CapacitorPlugin;

import java.io.File;
import java.io.FileOutputStream;
import java.io.InputStream;
import java.io.OutputStream;
import java.net.HttpURLConnection;
import java.net.URL;
import java.security.MessageDigest;
import java.util.Locale;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;

/**
 * In-app APK update (spec §3).
 *
 * Android does not allow silent installation for normal apps. This plugin therefore:
 *  1. checks / opens the "install unknown apps" permission screen,
 *  2. downloads the APK over HTTPS into the app cache, reporting progress,
 *  3. verifies its SHA-256 against the value published by the server,
 *  4. hands the verified file to the system installer, where the user taps "Install".
 */
@CapacitorPlugin(name = "ApkUpdater")
public class ApkUpdaterPlugin extends Plugin {

    private static final String UPDATE_DIR = "updates";
    private static final String UPDATE_FILE = "awakenfit-update.apk";
    private final ExecutorService executor = Executors.newSingleThreadExecutor();

    @PluginMethod
    public void canInstallPackages(PluginCall call) {
        JSObject result = new JSObject();
        result.put("allowed", getContext().getPackageManager().canRequestPackageInstalls());
        call.resolve(result);
    }

    @PluginMethod
    public void openInstallSettings(PluginCall call) {
        try {
            Intent intent = new Intent(Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES,
                    Uri.parse("package:" + getContext().getPackageName()));
            intent.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK);
            getContext().startActivity(intent);
            call.resolve();
        } catch (ActivityNotFoundException e) {
            call.reject("Settings screen not available", "SETTINGS_UNAVAILABLE", e);
        }
    }

    @PluginMethod
    public void download(PluginCall call) {
        final String url = call.getString("url");
        final String expectedSha = call.getString("sha256");
        if (url == null || expectedSha == null || expectedSha.trim().length() != 64) {
            call.reject("url and a 64-character sha256 are required", "INVALID_ARGUMENTS");
            return;
        }
        if (!url.startsWith("https://") && !BuildConfig.DEBUG) {
            call.reject("APK URL must use https", "INSECURE_URL");
            return;
        }

        executor.execute(() -> {
            File dir = new File(getContext().getCacheDir(), UPDATE_DIR);
            File target = new File(dir, UPDATE_FILE);
            HttpURLConnection connection = null;
            try {
                if (!dir.exists() && !dir.mkdirs()) throw new IllegalStateException("Cannot create cache dir");
                if (target.exists() && !target.delete()) throw new IllegalStateException("Cannot replace old file");

                connection = (HttpURLConnection) new URL(url).openConnection();
                connection.setConnectTimeout(15000);
                connection.setReadTimeout(30000);
                connection.setInstanceFollowRedirects(true);
                int status = connection.getResponseCode();
                if (status < 200 || status >= 300) throw new IllegalStateException("HTTP " + status);

                long total = connection.getContentLengthLong();
                MessageDigest digest = MessageDigest.getInstance("SHA-256");
                long downloaded = 0;
                int lastPercent = -1;
                byte[] buffer = new byte[64 * 1024];

                try (InputStream in = connection.getInputStream(); OutputStream out = new FileOutputStream(target)) {
                    int read;
                    while ((read = in.read(buffer)) != -1) {
                        out.write(buffer, 0, read);
                        digest.update(buffer, 0, read);
                        downloaded += read;
                        int percent = total > 0 ? (int) Math.min(100, downloaded * 100 / total) : 0;
                        if (percent != lastPercent) {
                            lastPercent = percent;
                            JSObject progress = new JSObject();
                            progress.put("downloaded", downloaded);
                            progress.put("total", total);
                            progress.put("percent", percent);
                            notifyListeners("downloadProgress", progress);
                        }
                    }
                }

                String actual = toHex(digest.digest());
                if (!actual.equalsIgnoreCase(expectedSha.trim())) {
                    //noinspection ResultOfMethodCallIgnored
                    target.delete();
                    call.reject("CHECKSUM_MISMATCH: expected " + expectedSha + " but got " + actual, "CHECKSUM_MISMATCH");
                    return;
                }

                JSObject result = new JSObject();
                result.put("path", target.getAbsolutePath());
                call.resolve(result);
            } catch (Exception e) {
                //noinspection ResultOfMethodCallIgnored
                target.delete();
                call.reject(e.getMessage() != null ? e.getMessage() : "Download failed", "DOWNLOAD_FAILED", e);
            } finally {
                if (connection != null) connection.disconnect();
            }
        });
    }

    @PluginMethod
    public void install(PluginCall call) {
        String path = call.getString("path");
        File expectedDir = new File(getContext().getCacheDir(), UPDATE_DIR);
        if (path == null) {
            call.reject("path is required", "INVALID_ARGUMENTS");
            return;
        }
        File file = new File(path);
        // Only install the file this plugin downloaded and verified.
        if (!file.exists() || !expectedDir.equals(file.getParentFile())) {
            call.reject("Update file not found", "FILE_NOT_FOUND");
            return;
        }
        if (!getContext().getPackageManager().canRequestPackageInstalls()) {
            call.reject("Install permission not granted", "PERMISSION_REQUIRED");
            return;
        }

        Uri uri = FileProvider.getUriForFile(getContext(), getContext().getPackageName() + ".fileprovider", file);
        Intent intent = new Intent(Intent.ACTION_VIEW);
        intent.setDataAndType(uri, "application/vnd.android.package-archive");
        intent.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION | Intent.FLAG_ACTIVITY_NEW_TASK);
        try {
            getContext().startActivity(intent);
            call.resolve();
        } catch (ActivityNotFoundException e) {
            call.reject("No installer available", "INSTALLER_UNAVAILABLE", e);
        }
    }

    private static String toHex(byte[] bytes) {
        StringBuilder sb = new StringBuilder(bytes.length * 2);
        for (byte b : bytes) sb.append(String.format(Locale.ROOT, "%02x", b));
        return sb.toString();
    }
}
