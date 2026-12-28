package com.example.residencia;

import android.app.AlarmManager;
import android.app.PendingIntent;
import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;
import android.content.SharedPreferences;

import org.json.JSONArray;
import org.json.JSONObject;

public class BootReceiver extends BroadcastReceiver {

    // Offsets (coinciden con MainActivity)
    private static final int ALARM_NOTA_OFFSET = 100000;
    private static final int ALARM_REC_OFFSET = 200000;
    private static final int ALARM_TAREA_OFFSET = 400000;

    @Override
    public void onReceive(Context context, Intent intent) {
        String action = intent.getAction();
        if (action == null) return;

        if (Intent.ACTION_BOOT_COMPLETED.equals(action)
                || Intent.ACTION_MY_PACKAGE_REPLACED.equals(action)) {
            try {
                reprogramarResumen(context);
                reprogramarAlarmasIndividuales(context);
                // ✅ FIX Bug 12b: reprogramar las 3 pausas
                reprogramarPausasTareas(context);
                reprogramarPausasNotas(context);
                reprogramarPausasRecordatorios(context);
            } catch (Exception e) {
                android.util.Log.e("Residencia", "Error reprogramando alarmas tras boot", e);
            }
        }
    }

    private void reprogramarResumen(Context context) {
        AlarmManager alarmManager = (AlarmManager) context.getSystemService(Context.ALARM_SERVICE);
        Intent i = new Intent(context, AlarmaNotificacionReceiver.class);
        PendingIntent pi = PendingIntent.getBroadcast(
                context, 0, i,
                PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);

        long intervalo = 2 * 60 * 60 * 1000;
        long primeraVez = System.currentTimeMillis() + intervalo;

        if (alarmManager != null) {
            alarmManager.setInexactRepeating(
                    AlarmManager.RTC_WAKEUP, primeraVez, intervalo, pi);
            android.util.Log.d("Residencia", "Resumen reprogramado tras boot (cada 2 h)");
        }
    }

    private void reprogramarAlarmasIndividuales(Context context) {
        SharedPreferences prefs = context.getSharedPreferences("alarmas_pendientes", Context.MODE_PRIVATE);
        String json = prefs.getString("lista", "[]");

        // ✅ FIX Bug 12a: cargar pausas para saltar las que estén pausadas
        SharedPreferences pausasNotas = context.getSharedPreferences("pausas_notas", Context.MODE_PRIVATE);
        SharedPreferences pausasRecs = context.getSharedPreferences("recordatorios_pausa", Context.MODE_PRIVATE);
        SharedPreferences pausasTareas = context.getSharedPreferences("pausas_tareas", Context.MODE_PRIVATE);
        long ahora = System.currentTimeMillis();

        try {
            JSONArray arr = new JSONArray(json);
            int reprogramadas = 0;
            int saltadas = 0;

            for (int i = 0; i < arr.length(); i++) {
                JSONObject obj = arr.getJSONObject(i);
                String tipo = obj.optString("tipo", "");
                int id = obj.optInt("id", 0);
                String uuid = obj.optString("uuid", "");
                String titulo = obj.optString("titulo", "");
                String detalle = obj.optString("detalle", "");
                long ts = obj.optLong("ts", 0);

                if (id <= 0 || ts <= ahora) continue;

                // ✅ FIX Bug 12a: si está pausada, saltar (la pausa ya se reprograma en reprogramarPausas*)
                long hastaPausa = 0;
                switch (tipo) {
                    case "NotificacionNotaReceiver":
                        hastaPausa = pausasNotas.getLong("nota_" + id, 0);
                        break;
                    case "NotificacionRecordatorioReceiver":
                        hastaPausa = pausasRecs.getLong("pausa_" + id, 0);
                        break;
                    case "NotificacionTareaReceiver":
                        hastaPausa = pausasTareas.getLong("tarea_" + id, 0);
                        break;
                }
                if (hastaPausa > ahora) {
                    saltadas++;
                    continue;   // no reprogramar la original; ya se reprograma la del fin de pausa
                }

                Class<?> receiverClass = null;
                String extraKey = null;
                int requestOffset = 0;

                switch (tipo) {
                    case "NotificacionNotaReceiver":
                        receiverClass = NotificacionNotaReceiver.class;
                        extraKey = "notaId";
                        requestOffset = ALARM_NOTA_OFFSET;
                        break;
                    case "NotificacionRecordatorioReceiver":
                        receiverClass = NotificacionRecordatorioReceiver.class;
                        extraKey = "recordatorioId";
                        requestOffset = ALARM_REC_OFFSET;
                        break;
                    case "NotificacionTareaReceiver":
                        receiverClass = NotificacionTareaReceiver.class;
                        extraKey = "mantenimientoId";
                        requestOffset = ALARM_TAREA_OFFSET;
                        break;
                }

                if (receiverClass == null) continue;

                Intent i2 = new Intent(context, receiverClass);
                i2.putExtra(extraKey, id);
                i2.putExtra("uuid", uuid);
                i2.putExtra("titulo", titulo);
                i2.putExtra("detalle", detalle);

                PendingIntent pi = PendingIntent.getBroadcast(
                        context, id + requestOffset, i2,
                        PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);

                AlarmManager am = (AlarmManager) context.getSystemService(Context.ALARM_SERVICE);
                if (am != null) {
                    // 🆕 J3: en Android 12+ comprobar canScheduleExactAlarms()
                    if (android.os.Build.VERSION.SDK_INT >= android.os.Build.VERSION_CODES.S) {
                        if (am.canScheduleExactAlarms()) {
                            am.setExactAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, ts, pi);
                        } else {
                            am.setAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, ts, pi);
                            android.util.Log.w("Residencia", "Alarma de boot inexacta (sin permiso exacto)");
                        }
                    } else if (android.os.Build.VERSION.SDK_INT >= android.os.Build.VERSION_CODES.M) {
                        am.setExactAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, ts, pi);
                    } else {
                        am.setExact(AlarmManager.RTC_WAKEUP, ts, pi);
                    }
                    reprogramadas++;
                }
            }
            android.util.Log.d("Residencia",
                    "Alarmas individuales reprogramadas tras boot: " + reprogramadas
                            + " (saltadas por pausa: " + saltadas + ")");
        } catch (Exception e) {
            android.util.Log.e("Residencia", "Error reprogramando alarmas individuales", e);
        }
    }

    private void reprogramarPausasTareas(Context context) {
        try {
            SharedPreferences prefs = context.getSharedPreferences("pausas_tareas", Context.MODE_PRIVATE);
            java.util.Map<String, ?> all = prefs.getAll();
            long ahora = System.currentTimeMillis();
            for (java.util.Map.Entry<String, ?> entry : all.entrySet()) {
                String key = entry.getKey();
                if (!key.startsWith("tarea_")) continue;
                Object v = entry.getValue();
                if (!(v instanceof Long)) continue;
                long hasta = (Long) v;
                if (hasta <= ahora) continue;
                int id = Integer.parseInt(key.substring("tarea_".length()));
                Intent intent = new Intent(context, NotificacionTareaReceiver.class);
                intent.putExtra("mantenimientoId", id);
                intent.putExtra("titulo", "Tarea");
                intent.putExtra("detalle", "Pausa finalizada");
                PendingIntent pi = PendingIntent.getBroadcast(
                        context, id + ALARM_TAREA_OFFSET, intent,
                        PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);
                AlarmManager am = (AlarmManager) context.getSystemService(Context.ALARM_SERVICE);
                if (am != null) {
                    // 🆕 J3: en Android 12+ comprobar canScheduleExactAlarms()
                    if (android.os.Build.VERSION.SDK_INT >= android.os.Build.VERSION_CODES.S) {
                        if (am.canScheduleExactAlarms()) {
                            am.setExactAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, hasta, pi);
                        } else {
                            am.setAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, hasta, pi);
                            android.util.Log.w("Residencia", "Alarma de boot inexacta (sin permiso exacto)");
                        }
                    } else if (android.os.Build.VERSION.SDK_INT >= android.os.Build.VERSION_CODES.M) {
                        am.setExactAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, hasta, pi);
                    } else {
                        am.setExact(AlarmManager.RTC_WAKEUP, hasta, pi);
                    }
                }
            }
        } catch (Exception e) {
            android.util.Log.e("Residencia", "Error reprogramando pausas de tareas", e);
        }
    }

    // ✅ FIX Bug 12b: reprogramar pausas de notas
    private void reprogramarPausasNotas(Context context) {
        try {
            SharedPreferences prefs = context.getSharedPreferences("pausas_notas", Context.MODE_PRIVATE);
            java.util.Map<String, ?> all = prefs.getAll();
            long ahora = System.currentTimeMillis();
            int reprogramadas = 0;
            for (java.util.Map.Entry<String, ?> entry : all.entrySet()) {
                String key = entry.getKey();
                if (!key.startsWith("nota_")) continue;
                Object v = entry.getValue();
                if (!(v instanceof Long)) continue;
                long hasta = (Long) v;
                if (hasta <= ahora) continue;
                int id = Integer.parseInt(key.substring("nota_".length()));
                Intent intent = new Intent(context, NotificacionNotaReceiver.class);
                intent.putExtra("notaId", id);
                intent.putExtra("titulo", "Recordatorio de nota");
                intent.putExtra("detalle", "Pausa finalizada");
                PendingIntent pi = PendingIntent.getBroadcast(
                        context, id + ALARM_NOTA_OFFSET, intent,
                        PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);
                AlarmManager am = (AlarmManager) context.getSystemService(Context.ALARM_SERVICE);
                if (am != null) {
                    // 🆕 J3: en Android 12+ comprobar canScheduleExactAlarms()
                    if (android.os.Build.VERSION.SDK_INT >= android.os.Build.VERSION_CODES.S) {
                        if (am.canScheduleExactAlarms()) {
                            am.setExactAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, hasta, pi);
                        } else {
                            am.setAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, hasta, pi);
                            android.util.Log.w("Residencia", "Alarma de boot inexacta (sin permiso exacto)");
                        }
                    } else if (android.os.Build.VERSION.SDK_INT >= android.os.Build.VERSION_CODES.M) {
                        am.setExactAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, hasta, pi);
                    } else {
                        am.setExact(AlarmManager.RTC_WAKEUP, hasta, pi);
                    }
                    reprogramadas++;
                }
            }
            android.util.Log.d("Residencia", "Pausas de notas reprogramadas tras boot: " + reprogramadas);
        } catch (Exception e) {
            android.util.Log.e("Residencia", "Error reprogramando pausas de notas", e);
        }
    }

    // ✅ FIX Bug 12b: reprogramar pausas de recordatorios
    private void reprogramarPausasRecordatorios(Context context) {
        try {
            SharedPreferences prefs = context.getSharedPreferences("recordatorios_pausa", Context.MODE_PRIVATE);
            java.util.Map<String, ?> all = prefs.getAll();
            long ahora = System.currentTimeMillis();
            int reprogramadas = 0;
            for (java.util.Map.Entry<String, ?> entry : all.entrySet()) {
                String key = entry.getKey();
                if (!key.startsWith("pausa_")) continue;
                Object v = entry.getValue();
                if (!(v instanceof Long)) continue;
                long hasta = (Long) v;
                if (hasta <= ahora) continue;
                int id = Integer.parseInt(key.substring("pausa_".length()));
                Intent intent = new Intent(context, NotificacionRecordatorioReceiver.class);
                intent.putExtra("recordatorioId", id);
                intent.putExtra("titulo", "Recordatorio");
                intent.putExtra("detalle", "Pausa finalizada");
                PendingIntent pi = PendingIntent.getBroadcast(
                        context, id + ALARM_REC_OFFSET, intent,
                        PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);
                AlarmManager am = (AlarmManager) context.getSystemService(Context.ALARM_SERVICE);
                if (am != null) {
                    // 🆕 J3: en Android 12+ comprobar canScheduleExactAlarms()
                    if (android.os.Build.VERSION.SDK_INT >= android.os.Build.VERSION_CODES.S) {
                        if (am.canScheduleExactAlarms()) {
                            am.setExactAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, hasta, pi);
                        } else {
                            am.setAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, hasta, pi);
                            android.util.Log.w("Residencia", "Alarma de boot inexacta (sin permiso exacto)");
                        }
                    } else if (android.os.Build.VERSION.SDK_INT >= android.os.Build.VERSION_CODES.M) {
                        am.setExactAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, hasta, pi);
                    } else {
                        am.setExact(AlarmManager.RTC_WAKEUP, hasta, pi);
                    }
                    reprogramadas++;
                }
            }
            android.util.Log.d("Residencia", "Pausas de recordatorios reprogramadas tras boot: " + reprogramadas);
        } catch (Exception e) {
            android.util.Log.e("Residencia", "Error reprogramando pausas de recordatorios", e);
        }
    }
}