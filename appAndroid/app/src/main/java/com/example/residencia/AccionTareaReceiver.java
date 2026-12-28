package com.example.residencia;

import android.app.AlarmManager;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;
import android.content.SharedPreferences;

import java.util.Calendar;

public class AccionTareaReceiver extends BroadcastReceiver {

    private static final String PREFS = "pausas_tareas";
    private static final int ALARM_OFFSET = 400000;   // coincide con MainActivity.programarNotificacionTarea
    private static final int NOTIF_OFFSET = 400000;   // coincide con NotificacionTareaReceiver

    @Override
    public void onReceive(Context context, Intent intent) {
        try {
            String action = intent.getAction();
            if (action == null) return;

            int mantenimientoId = intent.getIntExtra("mantenimientoId", 0);
            if (mantenimientoId <= 0) return;

            SharedPreferences prefs = context.getSharedPreferences(PREFS, Context.MODE_PRIVATE);
            long ahora = System.currentTimeMillis();
            String clave = "tarea_" + mantenimientoId;
            long hasta = 0;

            switch (action) {
                case "PAUSAR_30M":
                    hasta = ahora + (30 * 60 * 1000L);
                    prefs.edit().putLong(clave, hasta).apply();
                    android.util.Log.d("Residencia", "Tarea " + mantenimientoId + " pausada 30m");
                    cancelarNotificacion(context, mantenimientoId);
                    reprogramarAlarma(context, mantenimientoId, hasta);
                    break;

                case "PAUSAR_2H":
                    hasta = ahora + (2 * 60 * 60 * 1000L);
                    prefs.edit().putLong(clave, hasta).apply();
                    android.util.Log.d("Residencia", "Tarea " + mantenimientoId + " pausada 2h");
                    cancelarNotificacion(context, mantenimientoId);
                    reprogramarAlarma(context, mantenimientoId, hasta);
                    break;

                case "SILENCIAR_MANANA":
                    Calendar manana = Calendar.getInstance();
                    manana.add(Calendar.DAY_OF_MONTH, 1);
                    manana.set(Calendar.HOUR_OF_DAY, 7);
                    manana.set(Calendar.MINUTE, 0);
                    manana.set(Calendar.SECOND, 0);
                    hasta = manana.getTimeInMillis();
                    prefs.edit().putLong(clave, hasta).apply();
                    android.util.Log.d("Residencia", "Tarea " + mantenimientoId + " silenciada hasta mañana");
                    cancelarNotificacion(context, mantenimientoId);
                    reprogramarAlarma(context, mantenimientoId, hasta);
                    break;

                case "MARCAR_VISTO":
                    // Quitar pausa si la había
                    prefs.edit().remove(clave).apply();
                    // Guardar "visto" para que la app lo lea al abrir
                    context.getSharedPreferences("vistos_tareas", Context.MODE_PRIVATE)
                            .edit().putBoolean("tarea_" + mantenimientoId, true).apply();

                    // ✅ FIX Bug 11: decrementar contador persistente
                    try {
                        SharedPreferences cp = context.getSharedPreferences("contadores_persistente", Context.MODE_PRIVATE);
                        int n = cp.getInt("num_tareas", 0);
                        if (n > 0) cp.edit().putInt("num_tareas", n - 1).apply();
                    } catch (Exception e) {
                        android.util.Log.w("Residencia", "Error decrementando num_tareas", e);
                    }

                    // ✅ Si la app está abierta, marcar el objeto JS al instante
                    try {
                        if (MainActivity.isRunning) {
                            MainActivity.marcarTareaVistaWeb(mantenimientoId);
                        }
                    } catch (Exception e) {
                        android.util.Log.w("Residencia", "Error marcarTareaVistaWeb", e);
                    }

                    cancelarNotificacion(context, mantenimientoId);
                    break;

                case "CANCELAR":
                    prefs.edit().remove(clave).apply();
                    cancelarNotificacion(context, mantenimientoId);
                    break;
            }
        } catch (Exception e) {
            android.util.Log.e("Residencia", "Error AccionTareaReceiver", e);
        }
        // Actualizar notificación persistente con los contadores guardados
        try {
            MainActivity.actualizarPersistenteDesdePrefs(context);
        } catch (Exception e) {
            android.util.Log.e("Residencia", "Error actualizando persistente", e);
        }
    }

    private void cancelarNotificacion(Context context, int mantenimientoId) {
        NotificationManager manager = (NotificationManager)
                context.getSystemService(Context.NOTIFICATION_SERVICE);
        if (manager != null) {
            manager.cancel(mantenimientoId + NOTIF_OFFSET);
        }
    }

    private void reprogramarAlarma(Context context, int mantenimientoId, long hasta) {
        try {
            Intent intent = new Intent(context, NotificacionTareaReceiver.class);
            intent.putExtra("mantenimientoId", mantenimientoId);
            intent.putExtra("titulo", "Tarea");
            intent.putExtra("detalle", "Pausa finalizada");

            PendingIntent pi = PendingIntent.getBroadcast(
                    context, mantenimientoId + ALARM_OFFSET, intent,
                    PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);

            AlarmManager am = (AlarmManager) context.getSystemService(Context.ALARM_SERVICE);
            if (am == null) return;

// 🆕 J3: en Android 12+ comprobar canScheduleExactAlarms()
            if (android.os.Build.VERSION.SDK_INT >= android.os.Build.VERSION_CODES.S) {
                if (am.canScheduleExactAlarms()) {
                    am.setExactAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, hasta, pi);
                } else {
                    am.setAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, hasta, pi);
                    android.util.Log.w("Residencia", "Alarma tarea inexacta (sin permiso exacto)");
                }
            } else if (android.os.Build.VERSION.SDK_INT >= android.os.Build.VERSION_CODES.M) {
                am.setExactAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, hasta, pi);
            } else {
                am.setExact(AlarmManager.RTC_WAKEUP, hasta, pi);
            }

            android.util.Log.d("Residencia",
                    "Alarma tarea " + mantenimientoId + " reprogramada para " + new java.util.Date(hasta));
        } catch (Exception e) {
            android.util.Log.e("Residencia", "Error reprogramando alarma tarea", e);
        }
    }
}