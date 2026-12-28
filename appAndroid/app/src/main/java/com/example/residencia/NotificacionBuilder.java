package com.example.residencia;

import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.content.Context;
import android.content.Intent;
import android.media.RingtoneManager;
import android.net.Uri;
import android.os.Build;
import androidx.core.app.NotificationCompat;

/**
 * Helper común para construir y mostrar notificaciones de la residencia.
 * Centraliza el estilo visual y la lógica repetida de los 3 receivers.
 */
public class NotificacionBuilder {

    public static final String CANAL_NOTAS = "residencia_notas";
    public static final String CANAL_RECORDATORIOS = "residencia_recordatorios";
    public static final String CANAL_TAREAS = "residencia_tareas";
    public static final int COLOR_APP = 0xFF6366F1; // índigo

    /**
     * Crea (si no existe) el canal de notificaciones.
     */
    public static void crearCanal(Context context, String canalId, String nombre, String descripcion) {
        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.O) return;

        NotificationManager manager = (NotificationManager)
                context.getSystemService(Context.NOTIFICATION_SERVICE);
        if (manager == null) return;

        NotificationChannel canal = new NotificationChannel(
                canalId, nombre, NotificationManager.IMPORTANCE_HIGH);
        canal.setDescription(descripcion);
        canal.enableVibration(true);
        canal.enableLights(true);
        canal.setLightColor(COLOR_APP);
        canal.setShowBadge(true);
        manager.createNotificationChannel(canal);
    }

    /**
     * Muestra una notificación con estilo común.
     *
     * @param context       Contexto
     * @param notifId       ID de la notificación
     * @param canalId       Canal de la notificación
     * @param titulo        Título
     * @param detalle       Texto
     * @param piApp         PendingIntent al pulsar la notificación
     * @param grupo         Grupo de agrupación ("grupo_notas", etc.)
     * @param acciones      Array de "Accion" (icono, texto, pendingIntent)
     */
    public static void mostrar(Context context, int notifId, String canalId,
                               String titulo, String detalle,
                               PendingIntent piApp, String grupo,
                               Accion... acciones) {

        NotificationManager manager = (NotificationManager)
                context.getSystemService(Context.NOTIFICATION_SERVICE);
        if (manager == null) return;

        android.graphics.Bitmap largeIcon = null;
        try {
            largeIcon = android.graphics.BitmapFactory.decodeResource(
                    context.getResources(), R.mipmap.ic_launcher);
        } catch (Exception e) {}

        Uri sonido = RingtoneManager.getDefaultUri(RingtoneManager.TYPE_NOTIFICATION);

        NotificationCompat.Builder builder =
                new NotificationCompat.Builder(context, canalId)
                        .setSmallIcon(R.drawable.ic_notification)
                        .setLargeIcon(largeIcon)
                        .setColor(COLOR_APP)
                        .setContentTitle(titulo)
                        .setContentText(detalle)
                        .setStyle(new NotificationCompat.BigTextStyle().bigText(detalle))
                        .setPriority(NotificationCompat.PRIORITY_HIGH)
                        .setCategory(NotificationCompat.CATEGORY_REMINDER)
                        .setVisibility(NotificationCompat.VISIBILITY_PUBLIC)
                        .setAutoCancel(true)
                        .setContentIntent(piApp)
                        .setSound(sonido)
                        .setVibrate(new long[]{0, 300, 200, 300})
                        .setGroup(grupo)
                        .setGroupSummary(false);

        if (acciones != null) {
            for (Accion a : acciones) {
                builder.addAction(a.icono, a.texto, a.pendingIntent);
            }
        }

        manager.notify(notifId, builder.build());
    }

    /**
     * Cancela una notificación.
     */
    public static void cancelar(Context context, int notifId) {
        NotificationManager manager = (NotificationManager)
                context.getSystemService(Context.NOTIFICATION_SERVICE);
        if (manager != null) manager.cancel(notifId);
    }

    /**
     * Estructura simple para definir un botón.
     */
    public static class Accion {
        public final int icono;
        public final String texto;
        public final PendingIntent pendingIntent;

        public Accion(int icono, String texto, PendingIntent pendingIntent) {
            this.icono = icono;
            this.texto = texto;
            this.pendingIntent = pendingIntent;
        }
    }
}