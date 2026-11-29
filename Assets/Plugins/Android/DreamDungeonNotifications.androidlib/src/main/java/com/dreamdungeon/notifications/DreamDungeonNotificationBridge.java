package com.dreamdungeon.notifications;

import android.app.Activity;
import android.app.Notification;
import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.content.Context;
import android.content.Intent;
import android.content.pm.PackageManager;
import android.os.Build;

/**
 * Real Android Notification & Deep-Link bridge for DREAM DUNGEON.
 * Uses standard Android SDK NotificationManager / NotificationChannel (API 26+)
 * with zero external Gradle dependencies. Supports tapping a notification to open/resume the game.
 */
public final class DreamDungeonNotificationBridge {

    private static final String CHANNEL_ID = "dream_dungeon_general";
    private static final String CHANNEL_NAME = "DREAM DUNGEON Alerts";
    private static final String CHANNEL_DESC = "Achievements, Rewards, Events, and Announcements";
    private static final String EXTRA_TARGET = "dd_notif_target";
    private static final String EXTRA_PAYLOAD = "dd_notif_payload";

    private static int nextNotificationId = 4100;

    private DreamDungeonNotificationBridge() {}

    public static void ensureChannel(Activity activity) {
        if (activity == null) return;
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
            NotificationManager nm = (NotificationManager) activity.getSystemService(Context.NOTIFICATION_SERVICE);
            if (nm != null && nm.getNotificationChannel(CHANNEL_ID) == null) {
                NotificationChannel channel = new NotificationChannel(
                        CHANNEL_ID,
                        CHANNEL_NAME,
                        NotificationManager.IMPORTANCE_DEFAULT);
                channel.setDescription(CHANNEL_DESC);
                nm.createNotificationChannel(channel);
            }
        }
    }

    public static boolean areNotificationsEnabled(Activity activity) {
        if (activity == null) return false;
        if (Build.VERSION.SDK_INT >= 33) {
            if (activity.checkSelfPermission("android.permission.POST_NOTIFICATIONS") != PackageManager.PERMISSION_GRANTED) {
                return false;
            }
        }
        NotificationManager nm = (NotificationManager) activity.getSystemService(Context.NOTIFICATION_SERVICE);
        if (nm != null && Build.VERSION.SDK_INT >= Build.VERSION_CODES.N) {
            return nm.areNotificationsEnabled();
        }
        return true;
    }

    public static boolean showNotification(Activity activity, String title, String message, String targetScreen, String payload) {
        if (activity == null) return false;
        if (!areNotificationsEnabled(activity)) return false;

        ensureChannel(activity);

        NotificationManager nm = (NotificationManager) activity.getSystemService(Context.NOTIFICATION_SERVICE);
        if (nm == null) return false;

        Intent launchIntent = activity.getPackageManager().getLaunchIntentForPackage(activity.getPackageName());
        if (launchIntent == null) {
            launchIntent = new Intent(activity, activity.getClass());
        }
        launchIntent.setFlags(Intent.FLAG_ACTIVITY_SINGLE_TOP | Intent.FLAG_ACTIVITY_CLEAR_TOP);
        launchIntent.putExtra(EXTRA_TARGET, targetScreen != null ? targetScreen : "");
        launchIntent.putExtra(EXTRA_PAYLOAD, payload != null ? payload : "");

        int flags = PendingIntent.FLAG_UPDATE_CURRENT;
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.M) {
            flags |= PendingIntent.FLAG_IMMUTABLE;
        }

        int notifId = ++nextNotificationId;
        PendingIntent pendingIntent = PendingIntent.getActivity(activity, notifId, launchIntent, flags);

        Notification.Builder builder = Build.VERSION.SDK_INT >= Build.VERSION_CODES.O
                ? new Notification.Builder(activity, CHANNEL_ID)
                : new Notification.Builder(activity);

        int iconId = activity.getApplicationInfo().icon;
        builder.setSmallIcon(iconId)
                .setContentTitle(title != null ? title : "DREAM DUNGEON")
                .setContentText(message != null ? message : "")
                .setAutoCancel(true)
                .setContentIntent(pendingIntent);

        nm.notify(notifId, builder.build());
        return true;
    }

    public static String consumeLaunchTarget(Activity activity) {
        if (activity == null) return "";
        Intent intent = activity.getIntent();
        if (intent == null) return "";
        String target = intent.getStringExtra(EXTRA_TARGET);
        if (target != null && !target.isEmpty()) {
            intent.removeExtra(EXTRA_TARGET);
            return target;
        }
        return "";
    }

    public static String consumeLaunchPayload(Activity activity) {
        if (activity == null) return "";
        Intent intent = activity.getIntent();
        if (intent == null) return "";
        String payload = intent.getStringExtra(EXTRA_PAYLOAD);
        if (payload != null && !payload.isEmpty()) {
            intent.removeExtra(EXTRA_PAYLOAD);
            return payload;
        }
        return "";
    }
}
