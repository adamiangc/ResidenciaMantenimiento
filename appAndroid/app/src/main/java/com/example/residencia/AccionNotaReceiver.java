package com.example.residencia;

import android.app.AlarmManager;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;
import android.content.SharedPreferences;

import java.util.Calendar;

public class AccionNotaReceiver extends BroadcastReceiver {

    private static final String PREFS = "pausas_notas";
    private static final int ALARM_OFFSET = 100000;   // ✅ coincide con MainActivity.programarNotificacionNota
    private static final int NOTIF_OFFSET = 100000;   // ✅ coincide con NotificacionNotaReceiver

    @Override
    public void onReceive(Context context, Intent intent) {
        try {
            String action = intent.getAction();
            if (action == null) return;

            int notaId = intent.getIntExtra("notaId", 0);
            if (notaId <= 0) return;

            SharedPreferences prefs = context.getSharedPreferences(PREFS, Context.MODE_PRIVATE);
            long ahora = System.currentTimeMillis();
            String clave = "nota_" + notaId;
            long hasta = 0;

            switch (action) {
                case "PAUSAR_30M":
                    hasta = ahora + (30 * 60 * 1000L);
                    prefs.edit().putLong(clave, hasta).apply();
                    android.util.Log.d("Residencia", "Nota " + notaId + " pausada 30m");
                    cancelarNotificacion(context, notaId);
                    reprogramarAlarma(context, notaId, hasta);
                    break;

                case "PAUSAR_2H":
                    hasta = ahora + (2 * 60 * 60 * 1000L);
                    prefs.edit().putLong(clave, hasta).apply();
                    android.util.Log.d("Residencia", "Nota " + notaId + " pausada 2h");
                    cancelarNotificacion(context, notaId);
                    reprogramarAlarma(context, notaId, hasta);
                    break;

                case "SILENCIAR_MANANA":
                    Calendar manana = Calendar.getInstance();
                    manana.add(Calendar.DAY_OF_MONTH, 1);
                    manana.set(Calendar.HOUR_OF_DAY, 7);
                    manana.set(Calendar.MINUTE, 0);
                    manana.set(Calendar.SECOND, 0);
                    hasta = manana.getTimeInMillis();
                    prefs.edit().putLong(clave, hasta).apply();
                    android.util.Log.d("Residencia", "Nota " + notaId + " silenciada hasta mañana");
                    cancelarNotificacion(context, notaId);
                    reprogramarAlarma(context, notaId, hasta);
                    break;

                case "MARCAR_VISTO":
                    // Quitar pausa si la había
                    prefs.edit().remove(clave).apply();
                    // Guardar "visto" para que la app lo lea al abrir
                    context.getSharedPreferences("vistos_notas", Context.MODE_PRIVATE)
                            .edit().putBoolean("nota_" + notaId, true).apply();

                    // ✅ FIX Bug 9: decrementar contador persistente
                    try {
                        SharedPreferences cp = context.getSharedPreferences("contadores_persistente", Context.MODE_PRIVATE);
                        int n = cp.getInt("num_notas", 0);
                        if (n > 0) cp.edit().putInt("num_notas", n - 1).apply();
                    } catch (Exception e) {
                        android.util.Log.w("Residencia", "Error decrementando num_notas", e);
                    }

                    // ✅ Si la app está abierta, marcar el objeto JS al instante
                    try {
                        if (MainActivity.isRunning) {
                            MainActivity.marcarNotaVistaWeb(notaId);
                        }
                    } catch (Exception e) {
                        android.util.Log.w("Residencia", "Error marcarNotaVistaWeb", e);
                    }

                    cancelarNotificacion(context, notaId);
                    break;

                case "CANCELAR":
                    prefs.edit().remove(clave).apply();
                    cancelarNotificacion(context, notaId);
                    break;
            }
        } catch (Exception e) {
            android.util.Log.e("Residencia", "Error AccionNotaReceiver", e);
        }
        // Actualizar notificación persistente con los contadores guardados
        try {
            MainActivity.actualizarPersistenteDesdePrefs(context);
        } catch (Exception e) {
            android.util.Log.e("Residencia", "Error actualizando persistente", e);
        }
    }

    private void cancelarNotificacion(Context context, int notaId) {
        NotificationManager manager = (NotificationManager)
                context.getSystemService(Context.NOTIFICATION_SERVICE);
        // ✅ FIX Bug 3: usar +100000 (coincide con NotificacionNotaReceiver)
        if (manager != null) manager.cancel(notaId + NOTIF_OFFSET);
    }

    private void reprogramarAlarma(Context context, int notaId, long hasta) {
        try {
            Intent intent = new Intent(context, NotificacionNotaReceiver.class);
            intent.putExtra("notaId", notaId);
            intent.putExtra("titulo", "Recordatorio de nota");
            intent.putExtra("detalle", "Pausa finalizada");

            // ✅ FIX Bug 2: usar +100000 (coincide con MainActivity.programarAlarma)
            PendingIntent pi = PendingIntent.getBroadcast(
                    context, notaId + ALARM_OFFSET, intent,
                    PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);

            AlarmManager am = (AlarmManager) context.getSystemService(Context.ALARM_SERVICE);
            if (am == null) return;

// 🆕 J3: en Android 12+ comprobar canScheduleExactAlarms()
            if (android.os.Build.VERSION.SDK_INT >= android.os.Build.VERSION_CODES.S) {
                if (am.canScheduleExactAlarms()) {
                    am.setExactAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, hasta, pi);
                } else {
                    am.setAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, hasta, pi);
                    android.util.Log.w("Residencia", "Alarma nota inexacta (sin permiso exacto)");
                }
            } else if (android.os.Build.VERSION.SDK_INT >= android.os.Build.VERSION_CODES.M) {
                am.setExactAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, hasta, pi);
            } else {
                am.setExact(AlarmManager.RTC_WAKEUP, hasta, pi);
            }

            android.util.Log.d("Residencia",
                    "Alarma reprogramada nota " + notaId + " para " + new java.util.Date(hasta));
        } catch (Exception e) {
            android.util.Log.e("Residencia", "Error reprogramando alarma nota", e);
        }
    }
}