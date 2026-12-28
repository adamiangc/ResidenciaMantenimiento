package com.example.residencia;

import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;
import android.content.SharedPreferences;
import android.os.Build;
import androidx.core.app.NotificationCompat;

public class AlarmaNotificacionReceiver extends BroadcastReceiver {

    private static final String PREFS_NAME = "ResidenciaPrefs";
    private static final String CANAL_ID = "residencia_avisos";

    @Override
    public void onReceive(Context context, Intent intent) {
        try {
            // Comprobar horario de silencio
            if (MainActivity.estaEnHorarioSilencio(context)) {
                android.util.Log.d("Residencia", "Silencio activo, no se muestra notificación");
                return;
            }
            SharedPreferences prefs = context.getSharedPreferences(PREFS_NAME, Context.MODE_PRIVATE);

            // ── TAREAS ──
            int tPend = prefs.getInt("tareas_pendientes", 0);
            int tRetr = prefs.getInt("tareas_retrasadas", 0);
            int tHoy  = prefs.getInt("tareas_hoy", 0);

            // ── NOTAS ──
            int nPend = prefs.getInt("notas_pendientes", 0);
            int nRetr = prefs.getInt("notas_atrasadas", 0);
            int nHoy  = prefs.getInt("notas_hoy", 0);

            android.util.Log.d("Residencia",
                    "Alarma: tareas=" + tPend + "/" + tRetr + "/" + tHoy +
                            " notas=" + nPend + "/" + nRetr + "/" + nHoy);

            if (tPend > 0 || tRetr > 0 || tHoy > 0) {
                String texto = tPend + " pendientes · " +
                        tRetr + " retrasadas · " +
                        tHoy  + " para hoy";
                lanzarNotificacion(context, 1001,
                        "⚠️ Tareas pendientes", texto);
            }

            if (nPend > 0 || nRetr > 0 || nHoy > 0) {
                String texto = nPend + " pendientes · " +
                        nRetr + " retrasadas · " +
                        nHoy  + " para hoy";
                lanzarNotificacion(context, 1002,
                        "📝 Notas pendientes", texto);
            }

            // ✅ FIX Bug 13: si todos los contadores están a 0,
            //    lanzar un recordatorio suave en lugar de no hacer nada.
            //    (Pasa cuando la app lleva días cerrada y JS no ha recalculado.)
            if (tPend + tRetr + tHoy + nPend + nRetr + nHoy == 0) {
                lanzarNotificacion(context, 1003,
                        "📋 Residencia",
                        "Abre la app para revisar tus pendientes");
            }
        } catch (Exception e) {
            android.util.Log.e("Residencia", "Error en AlarmaNotificacionReceiver", e);
        }
    }

    private void lanzarNotificacion(Context context, int id, String titulo, String texto) {
        NotificationManager manager = (NotificationManager)
                context.getSystemService(Context.NOTIFICATION_SERVICE);
        if (manager == null) return;

        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
            NotificationChannel canal = new NotificationChannel(
                    CANAL_ID,
                    "Avisos de residencia",
                    NotificationManager.IMPORTANCE_HIGH);
            canal.setDescription("Notificaciones de mantenimientos y notas");
            manager.createNotificationChannel(canal);
        }

        // Al pulsar la notificación → abrir MainActivity
        Intent abrirApp = new Intent(context, MainActivity.class);
        abrirApp.setFlags(Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_CLEAR_TOP);

        PendingIntent piApp = PendingIntent.getActivity(
                context,
                id,
                abrirApp,
                PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);

        NotificationCompat.Builder builder = new NotificationCompat.Builder(context, CANAL_ID)
                .setSmallIcon(R.drawable.ic_notification)
                .setContentTitle(titulo)
                .setContentText(texto)
                .setPriority(NotificationCompat.PRIORITY_HIGH)
                .setAutoCancel(true)
                .setContentIntent(piApp);

        manager.notify(id, builder.build());
    }
}