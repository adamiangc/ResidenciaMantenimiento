package com.example.residencia;

import android.app.AlarmManager;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;
import android.content.SharedPreferences;

import java.util.Calendar;

public class AccionRecordatorioReceiver extends BroadcastReceiver {

    private static final String PREFS = "recordatorios_pausa";
    // ✅ FIX Bug 4: DOS offsets distintos
    private static final int ALARM_OFFSET = 200000;   // coincide con MainActivity.programarNotificacionRecordatorio
    private static final int NOTIF_OFFSET = 300000;   // coincide con NotificacionRecordatorioReceiver

    @Override
    public void onReceive(Context context, Intent intent) {
        try {
            String action = intent.getAction();
            if (action == null) return;

            int recordatorioId = intent.getIntExtra("recordatorioId", 0);
            if (recordatorioId <= 0) return;

            SharedPreferences prefs = context.getSharedPreferences(PREFS, Context.MODE_PRIVATE);
            long ahora = System.currentTimeMillis();
            String clave = "pausa_" + recordatorioId;
            long hasta = 0;

            switch (action) {
                case "PAUSAR_30M":
                    hasta = ahora + (30 * 60 * 1000L);
                    prefs.edit().putLong(clave, hasta).apply();
                    android.util.Log.d("Residencia", "Recordatorio " + recordatorioId + " pausado 30m");
                    cancelarNotificacion(context, recordatorioId);
                    reprogramarAlarma(context, recordatorioId, hasta);
                    break;

                case "PAUSAR_2H":
                    hasta = ahora + (2 * 60 * 60 * 1000L);
                    prefs.edit().putLong(clave, hasta).apply();
                    android.util.Log.d("Residencia", "Recordatorio " + recordatorioId + " pausado 2h");
                    cancelarNotificacion(context, recordatorioId);
                    reprogramarAlarma(context, recordatorioId, hasta);
                    break;

                case "SILENCIAR_MANANA":
                    Calendar manana = Calendar.getInstance();
                    manana.add(Calendar.DAY_OF_MONTH, 1);
                    manana.set(Calendar.HOUR_OF_DAY, 7);
                    manana.set(Calendar.MINUTE, 0);
                    manana.set(Calendar.SECOND, 0);
                    hasta = manana.getTimeInMillis();
                    prefs.edit().putLong(clave, hasta).apply();
                    android.util.Log.d("Residencia", "Recordatorio " + recordatorioId + " silenciado hasta mañana");
                    cancelarNotificacion(context, recordatorioId);
                    reprogramarAlarma(context, recordatorioId, hasta);
                    break;

                case "MARCAR_VISTO":
                    // Quitar pausa si la había
                    prefs.edit().remove(clave).apply();
                    // Guardar "visto" para que la app lo lea al abrir
                    context.getSharedPreferences("vistos_recordatorios", Context.MODE_PRIVATE)
                            .edit().putBoolean("rec_" + recordatorioId, true).apply();

                    // ✅ FIX Bug 10: decrementar contador persistente
                    try {
                        SharedPreferences cp = context.getSharedPreferences("contadores_persistente", Context.MODE_PRIVATE);
                        int n = cp.getInt("num_recordatorios", 0);
                        if (n > 0) cp.edit().putInt("num_recordatorios", n - 1).apply();
                    } catch (Exception e) {
                        android.util.Log.w("Residencia", "Error decrementando num_recordatorios", e);
                    }

                    // ✅ Si la app está abierta, marcar el objeto JS al instante
                    try {
                        if (MainActivity.isRunning) {
                            MainActivity.marcarRecordatorioVistoWeb(recordatorioId);
                        }
                    } catch (Exception e) {
                        android.util.Log.w("Residencia", "Error marcarRecordatorioVistoWeb", e);
                    }

                    cancelarNotificacion(context, recordatorioId);
                    break;

                case "CANCELAR":
                    prefs.edit().remove(clave).apply();
                    cancelarNotificacion(context, recordatorioId);
                    break;
            }
        } catch (Exception e) {
            android.util.Log.e("Residencia", "Error AccionRecordatorioReceiver", e);
        }
        // Actualizar notificación persistente con los contadores guardados
        try {
            MainActivity.actualizarPersistenteDesdePrefs(context);
        } catch (Exception e) {
            android.util.Log.e("Residencia", "Error actualizando persistente", e);
        }
    }

    private void cancelarNotificacion(Context context, int recordatorioId) {
        NotificationManager manager = (NotificationManager)
                context.getSystemService(Context.NOTIFICATION_SERVICE);
        // ✅ FIX Bug 4: usar NOTIF_OFFSET (300000) para la notificación
        if (manager != null) {
            manager.cancel(recordatorioId + NOTIF_OFFSET);
        }
    }

    private void reprogramarAlarma(Context context, int recordatorioId, long hasta) {
        try {
            Intent intent = new Intent(context, NotificacionRecordatorioReceiver.class);
            intent.putExtra("recordatorioId", recordatorioId);
            intent.putExtra("titulo", "Recordatorio");
            intent.putExtra("detalle", "Pausa finalizada");

            // ✅ FIX Bug 4: usar ALARM_OFFSET (200000) para la alarma
            PendingIntent pi = PendingIntent.getBroadcast(
                    context, recordatorioId + ALARM_OFFSET, intent,
                    PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);

            AlarmManager am = (AlarmManager) context.getSystemService(Context.ALARM_SERVICE);
            if (am == null) return;

// 🆕 J3: en Android 12+ comprobar canScheduleExactAlarms()
            if (android.os.Build.VERSION.SDK_INT >= android.os.Build.VERSION_CODES.S) {
                if (am.canScheduleExactAlarms()) {
                    am.setExactAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, hasta, pi);
                } else {
                    am.setAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, hasta, pi);
                    android.util.Log.w("Residencia", "Alarma recordatorio inexacta (sin permiso exacto)");
                }
            } else if (android.os.Build.VERSION.SDK_INT >= android.os.Build.VERSION_CODES.M) {
                am.setExactAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, hasta, pi);
            } else {
                am.setExact(AlarmManager.RTC_WAKEUP, hasta, pi);
            }

            android.util.Log.d("Residencia",
                    "Alarma recordatorio " + recordatorioId + " reprogramada para " + new java.util.Date(hasta));
        } catch (Exception e) {
            android.util.Log.e("Residencia", "Error reprogramando alarma recordatorio", e);
        }
    }
}