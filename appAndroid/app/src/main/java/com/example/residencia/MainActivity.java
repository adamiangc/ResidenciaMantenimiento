package com.example.residencia;

import android.annotation.SuppressLint;
import android.app.AlarmManager;
import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.content.Context;
import android.content.Intent;
import android.content.SharedPreferences;
import android.content.pm.PackageManager;
import android.net.Uri;
import android.os.Build;
import android.os.Bundle;
import android.provider.Settings;
import android.view.Menu;
import android.view.MenuItem;
import android.webkit.WebChromeClient;
import android.webkit.WebSettings;
import android.webkit.WebView;
import android.webkit.WebViewClient;
import android.widget.EditText;
import android.widget.Toast;

import androidx.appcompat.app.AlertDialog;
import androidx.appcompat.app.AppCompatActivity;
import androidx.core.app.NotificationCompat;
import androidx.core.splashscreen.SplashScreen;

import android.print.PrintAttributes;
import android.print.PrintDocumentAdapter;
import android.print.PrintManager;
import androidx.core.content.FileProvider;
import java.io.File;
import java.io.FileOutputStream;

public class MainActivity extends AppCompatActivity {

    private WebView myWebView;
    private SharedPreferences prefs;
    private static final String PREFS_NAME = "ResidenciaPrefs";
    private static final String KEY_IP = "pc_ip";
    public static volatile boolean isRunning = false;

    // 🆕 Instancia estática para que los receivers puedan llamar a JS
    // cuando la app está abierta (marcar vistos sin esperar a recargar)
    private static MainActivity instance = null;

    @Override
    protected void onResume() {
        super.onResume();
        isRunning = true;
        instance = this;
    }

    @Override
    protected void onPause() {
        super.onPause();
        isRunning = false;
    }

    @Override
    protected void onDestroy() {
        super.onDestroy();
        isRunning = false;
        if (instance == this) instance = null;
    }

    @Override
    @SuppressLint("SetJavaScriptEnabled")
    protected void onCreate(Bundle savedInstanceState) {

        SplashScreen splashScreen = SplashScreen.installSplashScreen(this);
        super.onCreate(savedInstanceState);
        setContentView(R.layout.activity_main);

        prefs = getSharedPreferences(PREFS_NAME, MODE_PRIVATE);
        myWebView = findViewById(R.id.webview);

        WebSettings webSettings = myWebView.getSettings();
        webSettings.setJavaScriptEnabled(true);
        webSettings.setDomStorageEnabled(true);
        webSettings.setAllowFileAccess(true);
        webSettings.setAllowContentAccess(true);
        myWebView.setWebChromeClient(new WebChromeClient());
        webSettings.setCacheMode(WebSettings.LOAD_DEFAULT);

        if (Build.VERSION.SDK_INT <= Build.VERSION_CODES.P) {
            if (checkSelfPermission(android.Manifest.permission.WRITE_EXTERNAL_STORAGE)
                    != PackageManager.PERMISSION_GRANTED) {
                requestPermissions(
                        new String[]{android.Manifest.permission.WRITE_EXTERNAL_STORAGE},
                        1002);
            }
        }

        // ═══════════════════════════════════════════════════════════
        // INTERFAZ JAVASCRIPT
        // ═══════════════════════════════════════════════════════════
        myWebView.addJavascriptInterface(new Object() {

            @android.webkit.JavascriptInterface
            public String getSavedIp() {
                return prefs.getString(KEY_IP, "");
            }

            @android.webkit.JavascriptInterface
            public void mostrarNotificacion(String titulo, String texto) {
                lanzarNotificacion(titulo, texto);
            }

            @android.webkit.JavascriptInterface
            public void guardarResumenTareas(int pendientes, int retrasadas, int hoy) {
                prefs.edit()
                        .putInt("tareas_pendientes", pendientes)
                        .putInt("tareas_retrasadas", retrasadas)
                        .putInt("tareas_hoy", hoy)
                        .apply();
                android.util.Log.d("Residencia", "Resumen guardado: " + pendientes + "/" + retrasadas + "/" + hoy);
            }

            // ═══════════════════════════════════════════════════════
            // NOTAS
            // ═══════════════════════════════════════════════════════

            @android.webkit.JavascriptInterface
            public void lanzarNotificacionNota(int notaId, String uuid,
                                               String titulo, String detalle) {
                try {
                    Intent intent = new Intent(MainActivity.this, NotificacionNotaReceiver.class);
                    intent.putExtra("notaId", notaId);
                    intent.putExtra("uuid", uuid);
                    intent.putExtra("titulo", titulo);
                    intent.putExtra("detalle", detalle);
                    sendBroadcast(intent);
                    android.util.Log.d("Residencia", "Notif nota lanzada: " + titulo);
                } catch (Exception e) {
                    android.util.Log.e("Residencia", "Error lanzarNotificacionNota", e);
                }
            }

            @android.webkit.JavascriptInterface
            public void programarNotificacionNota(int notaId, String uuid,
                                                  String titulo, String detalle,
                                                  long timestampMs) {
                programarAlarma(NotificacionNotaReceiver.class, notaId, "notaId",
                        uuid, titulo, detalle, timestampMs, 100000);
            }

            @android.webkit.JavascriptInterface
            public void cancelarNotificacionNota(int notaId) {
                cancelarAlarma(NotificacionNotaReceiver.class, notaId);
            }

            @android.webkit.JavascriptInterface
            public boolean puedeNotificarNotas() {
                SharedPreferences np = getSharedPreferences("notas_estado", MODE_PRIVATE);
                long ahora = System.currentTimeMillis();
                long pausada = np.getLong("pausada_hasta", 0);
                long silenciada = np.getLong("silenciada_hasta", 0);
                return pausada <= ahora && silenciada <= ahora;
            }

            @android.webkit.JavascriptInterface
            public void pausarNotas(int minutos) {
                SharedPreferences np = getSharedPreferences("notas_estado", MODE_PRIVATE);
                long hasta = System.currentTimeMillis() + (minutos * 60 * 1000L);
                np.edit()
                        .putLong("pausada_hasta", hasta)
                        .remove("silenciada_hasta")
                        .apply();
                android.util.Log.d("Residencia", "Notas pausadas " + minutos + " min");
            }

            @android.webkit.JavascriptInterface
            public void reanudarNotas() {
                SharedPreferences np = getSharedPreferences("notas_estado", MODE_PRIVATE);
                np.edit()
                        .remove("pausada_hasta")
                        .remove("silenciada_hasta")
                        .apply();
                android.util.Log.d("Residencia", "Notas reanudadas");
            }

            @android.webkit.JavascriptInterface
            public String estadoNotasTexto() {
                SharedPreferences np = getSharedPreferences("notas_estado", MODE_PRIVATE);
                long ahora = System.currentTimeMillis();
                long pausada = np.getLong("pausada_hasta", 0);
                long silenciada = np.getLong("silenciada_hasta", 0);

                if (pausada > ahora) {
                    long restante = (pausada - ahora) / 60000;
                    return "⏸️ Notas pausadas (" + restante + "m)";
                }
                if (silenciada > ahora) {
                    long restante = (silenciada - ahora) / 60000;
                    return "🔕 Notas silenciadas (" + restante + "m)";
                }
                return "🔔 Notas activas";
            }

            @android.webkit.JavascriptInterface
            public void guardarResumenNotas(int pendientes, int atrasadas, int hoy) {
                prefs.edit()
                        .putInt("notas_pendientes", pendientes)
                        .putInt("notas_atrasadas", atrasadas)
                        .putInt("notas_hoy", hoy)
                        .apply();
                android.util.Log.d("Residencia",
                        "Resumen notas guardado: " + pendientes + "/" + atrasadas + "/" + hoy);
            }

            // ═══════════════════════════════════════════════════════
            // RECORDATORIOS
            // ═══════════════════════════════════════════════════════

            @android.webkit.JavascriptInterface
            public void lanzarNotificacionRecordatorio(int recordatorioId, String uuid,
                                                       String titulo, String detalle) {
                try {
                    Intent intent = new Intent(MainActivity.this, NotificacionRecordatorioReceiver.class);
                    intent.putExtra("recordatorioId", recordatorioId);
                    intent.putExtra("uuid", uuid);
                    intent.putExtra("titulo", titulo);
                    intent.putExtra("detalle", detalle);
                    sendBroadcast(intent);
                    android.util.Log.d("Residencia", "Notif recordatorio lanzada: " + titulo);
                } catch (Exception e) {
                    android.util.Log.e("Residencia", "Error lanzarNotificacionRecordatorio", e);
                }
            }

            @android.webkit.JavascriptInterface
            public void programarNotificacionRecordatorio(int recordatorioId, String uuid,
                                                          String titulo, String detalle,
                                                          long timestampMs) {
                programarAlarma(NotificacionRecordatorioReceiver.class, recordatorioId, "recordatorioId",
                        uuid, titulo, detalle, timestampMs, 200000);
            }

            @android.webkit.JavascriptInterface
            public void cancelarNotificacionRecordatorio(int recordatorioId) {
                cancelarAlarma(NotificacionRecordatorioReceiver.class, recordatorioId);
            }

            // ═══════════════════════════════════════════════════════
            // TAREAS
            // ═══════════════════════════════════════════════════════

            @android.webkit.JavascriptInterface
            public void lanzarNotificacionTarea(int mantenimientoId, String uuid,
                                                String titulo, String detalle) {
                try {
                    Intent intent = new Intent(MainActivity.this, NotificacionTareaReceiver.class);
                    intent.putExtra("mantenimientoId", mantenimientoId);
                    intent.putExtra("uuid", uuid);
                    intent.putExtra("titulo", titulo);
                    intent.putExtra("detalle", detalle);
                    sendBroadcast(intent);
                    android.util.Log.d("Residencia", "Notif tarea lanzada: " + titulo);
                } catch (Exception e) {
                    android.util.Log.e("Residencia", "Error lanzarNotificacionTarea", e);
                }
            }

            @android.webkit.JavascriptInterface
            public void programarNotificacionTarea(int mantenimientoId, String uuid,
                                                   String titulo, String detalle,
                                                   long timestampMs) {
                // ✅ FIX Bug 1: usar 400000 (coincide con AccionTareaReceiver y NotificacionTareaReceiver)
                programarAlarma(NotificacionTareaReceiver.class, mantenimientoId, "mantenimientoId",
                        uuid, titulo, detalle, timestampMs, 400000);
            }

            @android.webkit.JavascriptInterface
            public void cancelarNotificacionTarea(int mantenimientoId) {
                cancelarAlarma(NotificacionTareaReceiver.class, mantenimientoId);
            }

            // ═══════════════════════════════════════════════════════
            // 🆕 PAUSAS Y VISTOS DE TAREAS
            // ═══════════════════════════════════════════════════════

            @android.webkit.JavascriptInterface
            public String getPausasTareas() {
                try {
                    SharedPreferences p = getSharedPreferences("pausas_tareas", MODE_PRIVATE);
                    java.util.Map<String, ?> all = p.getAll();
                    org.json.JSONObject json = new org.json.JSONObject();
                    long ahora = System.currentTimeMillis();
                    for (java.util.Map.Entry<String, ?> entry : all.entrySet()) {
                        String key = entry.getKey();
                        if (!key.startsWith("tarea_")) continue;
                        Object v = entry.getValue();
                        if (!(v instanceof Long)) continue;
                        long hasta = (Long) v;
                        if (hasta > ahora) {
                            String id = key.substring("tarea_".length());
                            json.put(id, hasta);
                        }
                    }
                    return json.toString();
                } catch (Exception e) {
                    return "{}";
                }
            }

            @android.webkit.JavascriptInterface
            public void setPausaTarea(int mantenimientoId, long hastaMs) {
                try {
                    getSharedPreferences("pausas_tareas", MODE_PRIVATE)
                            .edit().putLong("tarea_" + mantenimientoId, hastaMs).apply();
                } catch (Exception e) {}
            }

            @android.webkit.JavascriptInterface
            public void limpiarPausaTarea(int mantenimientoId) {
                try {
                    getSharedPreferences("pausas_tareas", MODE_PRIVATE)
                            .edit().remove("tarea_" + mantenimientoId).apply();
                } catch (Exception e) {}
            }

            @android.webkit.JavascriptInterface
            public void reprogramarAlarmaTarea(int mantenimientoId, long hastaMs, String titulo, String detalle) {
                programarAlarma(NotificacionTareaReceiver.class, mantenimientoId, "mantenimientoId",
                        "", titulo, detalle, hastaMs, 400000);
            }

            @android.webkit.JavascriptInterface
            public String getVistosTareas() {
                try {
                    SharedPreferences p = getSharedPreferences("vistos_tareas", MODE_PRIVATE);
                    java.util.Map<String, ?> all = p.getAll();
                    org.json.JSONObject json = new org.json.JSONObject();
                    for (java.util.Map.Entry<String, ?> entry : all.entrySet()) {
                        String key = entry.getKey();
                        if (!key.startsWith("tarea_")) continue;
                        Object v = entry.getValue();
                        if (v instanceof Boolean && (Boolean) v) {
                            String id = key.substring("tarea_".length());
                            json.put(id, true);
                        }
                    }
                    return json.toString();
                } catch (Exception e) {
                    return "{}";
                }
            }

            @android.webkit.JavascriptInterface
            public void limpiarVistosTareas() {
                try {
                    getSharedPreferences("vistos_tareas", MODE_PRIVATE).edit().clear().apply();
                } catch (Exception e) {}
            }

            // ═══════════════════════════════════════════════════════
            // 🆕 VISTOS DE NOTAS
            // ═══════════════════════════════════════════════════════

            @android.webkit.JavascriptInterface
            public String getVistosNotas() {
                try {
                    SharedPreferences p = getSharedPreferences("vistos_notas", MODE_PRIVATE);
                    java.util.Map<String, ?> all = p.getAll();
                    org.json.JSONObject json = new org.json.JSONObject();
                    for (java.util.Map.Entry<String, ?> entry : all.entrySet()) {
                        String key = entry.getKey();
                        if (!key.startsWith("nota_")) continue;
                        Object v = entry.getValue();
                        if (v instanceof Boolean && (Boolean) v) {
                            String id = key.substring("nota_".length());
                            json.put(id, true);
                        }
                    }
                    return json.toString();
                } catch (Exception e) {
                    return "{}";
                }
            }

            @android.webkit.JavascriptInterface
            public void limpiarVistosNotas() {
                try {
                    getSharedPreferences("vistos_notas", MODE_PRIVATE).edit().clear().apply();
                } catch (Exception e) {}
            }

            // ═══════════════════════════════════════════════════════
            // 🆕 VISTOS DE RECORDATORIOS
            // ═══════════════════════════════════════════════════════

            @android.webkit.JavascriptInterface
            public String getVistosRecordatorios() {
                try {
                    SharedPreferences p = getSharedPreferences("vistos_recordatorios", MODE_PRIVATE);
                    java.util.Map<String, ?> all = p.getAll();
                    org.json.JSONObject json = new org.json.JSONObject();
                    for (java.util.Map.Entry<String, ?> entry : all.entrySet()) {
                        String key = entry.getKey();
                        if (!key.startsWith("rec_")) continue;
                        Object v = entry.getValue();
                        if (v instanceof Boolean && (Boolean) v) {
                            String id = key.substring("rec_".length());
                            json.put(id, true);
                        }
                    }
                    return json.toString();
                } catch (Exception e) {
                    return "{}";
                }
            }

            @android.webkit.JavascriptInterface
            public void limpiarVistosRecordatorios() {
                try {
                    getSharedPreferences("vistos_recordatorios", MODE_PRIVATE).edit().clear().apply();
                } catch (Exception e) {}
            }

            @android.webkit.JavascriptInterface
            public String getPausasNotas() {
                try {
                    SharedPreferences p = getSharedPreferences("pausas_notas", MODE_PRIVATE);
                    java.util.Map<String, ?> all = p.getAll();
                    org.json.JSONObject json = new org.json.JSONObject();
                    long ahora = System.currentTimeMillis();
                    for (java.util.Map.Entry<String, ?> entry : all.entrySet()) {
                        String key = entry.getKey();
                        if (!key.startsWith("nota_")) continue;
                        Object v = entry.getValue();
                        if (!(v instanceof Long)) continue;
                        long hasta = (Long) v;
                        if (hasta > ahora) {
                            String id = key.substring("nota_".length());
                            json.put(id, hasta);
                        }
                    }
                    return json.toString();
                } catch (Exception e) {
                    return "{}";
                }
            }

            @android.webkit.JavascriptInterface
            public String getPausasRecordatorios() {
                try {
                    SharedPreferences p = getSharedPreferences("recordatorios_pausa", MODE_PRIVATE);
                    java.util.Map<String, ?> all = p.getAll();
                    org.json.JSONObject json = new org.json.JSONObject();
                    long ahora = System.currentTimeMillis();
                    for (java.util.Map.Entry<String, ?> entry : all.entrySet()) {
                        String key = entry.getKey();
                        if (!key.startsWith("pausa_")) continue;
                        Object v = entry.getValue();
                        if (!(v instanceof Long)) continue;
                        long hasta = (Long) v;
                        if (hasta > ahora) {
                            String id = key.substring("pausa_".length());
                            json.put(id, hasta);
                        }
                    }
                    return json.toString();
                } catch (Exception e) {
                    return "{}";
                }
            }

            @android.webkit.JavascriptInterface
            public void setPausaNota(int notaId, long hastaMs) {
                try {
                    getSharedPreferences("pausas_notas", MODE_PRIVATE)
                            .edit().putLong("nota_" + notaId, hastaMs).apply();
                    android.util.Log.d("Residencia", "Pausa nota " + notaId + " hasta " + hastaMs);
                } catch (Exception e) {}
            }

            @android.webkit.JavascriptInterface
            public void setPausaRecordatorio(int recId, long hastaMs) {
                try {
                    getSharedPreferences("recordatorios_pausa", MODE_PRIVATE)
                            .edit().putLong("pausa_" + recId, hastaMs).apply();
                    android.util.Log.d("Residencia", "Pausa recordatorio " + recId + " hasta " + hastaMs);
                } catch (Exception e) {}
            }

            @android.webkit.JavascriptInterface
            public void limpiarPausaNota(int notaId) {
                try {
                    getSharedPreferences("pausas_notas", MODE_PRIVATE)
                            .edit().remove("nota_" + notaId).apply();
                } catch (Exception e) {}
            }

            @android.webkit.JavascriptInterface
            public void limpiarPausaRecordatorio(int recId) {
                try {
                    getSharedPreferences("recordatorios_pausa", MODE_PRIVATE)
                            .edit().remove("pausa_" + recId).apply();
                } catch (Exception e) {}
            }

            @android.webkit.JavascriptInterface
            public void reprogramarAlarmaNota(int notaId, long hastaMs, String titulo, String detalle) {
                programarAlarma(NotificacionNotaReceiver.class, notaId, "notaId",
                        "", titulo, detalle, hastaMs, 100000);
            }

            @android.webkit.JavascriptInterface
            public void reprogramarAlarmaRecordatorio(int recId, long hastaMs, String titulo, String detalle) {
                programarAlarma(NotificacionRecordatorioReceiver.class, recId, "recordatorioId",
                        "", titulo, detalle, hastaMs, 200000);
            }

            @android.webkit.JavascriptInterface
            public void mostrarPendientesPersistente(int numNotas, int numRecordatorios, int numTareas) {
                try {
                    // Guardar contadores en SharedPreferences (para leerlos con la app cerrada)
                    getSharedPreferences("contadores_persistente", MODE_PRIVATE)
                            .edit()
                            .putInt("num_notas", numNotas)
                            .putInt("num_recordatorios", numRecordatorios)
                            .putInt("num_tareas", numTareas)
                            .apply();

                    NotificationManager manager = (NotificationManager) getSystemService(NOTIFICATION_SERVICE);
                    if (manager == null) return;

                    if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
                        NotificationChannel canal = new NotificationChannel(
                                "residencia_pendientes",
                                "Pendientes (siempre visible)",
                                NotificationManager.IMPORTANCE_LOW);
                        canal.setDescription("Resumen de pendientes (notas, recordatorios, tareas)");
                        canal.setShowBadge(false);
                        manager.createNotificationChannel(canal);
                    }

                    Intent abrirApp = new Intent(MainActivity.this, MainActivity.class);
                    abrirApp.setFlags(Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_CLEAR_TOP);
                    PendingIntent piApp = PendingIntent.getActivity(
                            MainActivity.this, 800001, abrirApp,
                            PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);

                    Intent verNota = new Intent(MainActivity.this, MainActivity.class);
                    verNota.setFlags(Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_CLEAR_TOP);
                    verNota.putExtra("abrir_proxima_nota", true);
                    PendingIntent piNota = PendingIntent.getActivity(
                            MainActivity.this, 800002, verNota,
                            PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);

                    Intent verRec = new Intent(MainActivity.this, MainActivity.class);
                    verRec.setFlags(Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_CLEAR_TOP);
                    verRec.putExtra("abrir_pestana", "record");
                    PendingIntent piRec = PendingIntent.getActivity(
                            MainActivity.this, 800003, verRec,
                            PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);

                    Intent verTar = new Intent(MainActivity.this, MainActivity.class);
                    verTar.setFlags(Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_CLEAR_TOP);
                    verTar.putExtra("abrir_pestana", "mant");
                    PendingIntent piTar = PendingIntent.getActivity(
                            MainActivity.this, 800004, verTar,
                            PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);

                    String titulo = "📋 Pendientes";
                    String texto = numNotas + " notas · " + numRecordatorios + " recordatorios · " + numTareas + " tareas";

                    NotificationCompat.Builder builder =
                            new NotificationCompat.Builder(MainActivity.this, "residencia_pendientes")
                                    .setSmallIcon(R.drawable.ic_notification)
                                    .setContentTitle(titulo)
                                    .setContentText(texto)
                                    .setStyle(new NotificationCompat.BigTextStyle().bigText(texto))
                                    .setPriority(NotificationCompat.PRIORITY_LOW)
                                    .setOngoing(true)
                                    .setAutoCancel(false)
                                    .setContentIntent(piApp)
                                    .addAction(R.drawable.ic_visibility, "Próxima nota", piNota)
                                    .addAction(R.drawable.ic_visibility, "Recordatorios", piRec)
                                    .addAction(R.drawable.ic_visibility, "Tareas", piTar);

                    manager.notify(800000, builder.build());

                    android.util.Log.d("Residencia", "Notificación persistente actualizada: " + texto);
                } catch (Exception e) {
                    android.util.Log.e("Residencia", "Error mostrarPendientesPersistente", e);
                }
            }

            @android.webkit.JavascriptInterface
            public void ocultarPendientesPersistente() {
                try {
                    getSharedPreferences("contadores_persistente", MODE_PRIVATE)
                            .edit()
                            .putInt("num_notas", 0)
                            .putInt("num_recordatorios", 0)
                            .putInt("num_tareas", 0)
                            .apply();

                    NotificationManager manager = (NotificationManager) getSystemService(NOTIFICATION_SERVICE);
                    if (manager != null) {
                        manager.cancel(800000);
                    }
                } catch (Exception e) {
                    android.util.Log.e("Residencia", "Error ocultarPendientesPersistente", e);
                }
            }

            @android.webkit.JavascriptInterface
            public void setHorarioSilencio(String desde, String hasta, boolean activo) {
                try {
                    getSharedPreferences("silenciar_horario", MODE_PRIVATE)
                            .edit()
                            .putString("desde", desde)
                            .putString("hasta", hasta)
                            .putBoolean("activo", activo)
                            .apply();
                    android.util.Log.d("Residencia", "Horario silencio: " + desde + "-" + hasta + " activo=" + activo);
                } catch (Exception e) {
                    android.util.Log.e("Residencia", "Error setHorarioSilencio", e);
                }
            }

            @android.webkit.JavascriptInterface
            public String getHorarioSilencio() {
                try {
                    SharedPreferences p = getSharedPreferences("silenciar_horario", MODE_PRIVATE);
                    org.json.JSONObject json = new org.json.JSONObject();
                    json.put("activo", p.getBoolean("activo", false));
                    json.put("desde", p.getString("desde", "22:00"));
                    json.put("hasta", p.getString("hasta", "08:00"));
                    return json.toString();
                } catch (Exception e) {
                    return "{}";
                }
            }

            @android.webkit.JavascriptInterface
            public void imprimirHTML(String html, String titulo) {
                runOnUiThread(() -> imprimirHtmlNativo(html, titulo));
            }

        }, "Android");

        // ═══════════════════════════════════════════════════════════
        // WEBVIEW CLIENT
        // ═══════════════════════════════════════════════════════════
        myWebView.setWebViewClient(new WebViewClient() {
            @Override
            public void onPageFinished(WebView view, String url) {
                String ip = prefs.getString(KEY_IP, "");
                if (!ip.isEmpty()) {
                    view.evaluateJavascript("javascript:if(typeof setIpFromApp==='function') setIpFromApp('" + ip + "');", null);
                }
            }
        });

        // Cargar el HTML local
        myWebView.loadUrl("file:///android_asset/residenciagmao.html");

        // Manejar intents que abren la app desde una notificación
        handleNotificationIntent(getIntent());

        // Pedir permiso de alarmas exactas (Android 12+)
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.S) {
            AlarmManager am = (AlarmManager) getSystemService(Context.ALARM_SERVICE);
            if (am != null && !am.canScheduleExactAlarms()) {
                Intent intentPermiso = new Intent(Settings.ACTION_REQUEST_SCHEDULE_EXACT_ALARM);
                intentPermiso.setData(Uri.parse("package:" + getPackageName()));
                startActivity(intentPermiso);
            }
        }

        // Pedir permiso de notificaciones (Android 13+)
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
            if (checkSelfPermission(android.Manifest.permission.POST_NOTIFICATIONS)
                    != PackageManager.PERMISSION_GRANTED) {
                requestPermissions(new String[]{android.Manifest.permission.POST_NOTIFICATIONS}, 1001);
            }
        }

        // Programar resumen genérico (cada 2 h)
        programarAlarmaNotificaciones();
    }

    @Override
    protected void onNewIntent(Intent intent) {
        super.onNewIntent(intent);
        setIntent(intent);
        handleNotificationIntent(intent);
    }

    // ═══════════════════════════════════════════════════════════
    // 🆕 MÉTODOS ESTÁTICOS PARA MARCAR VISTOS EN WEBVIEW
    // (llamados desde AccionNotaReceiver/AccionRecordatorioReceiver/AccionTareaReceiver
    //  cuando la app está abierta, para que el objeto JS quede marcado al instante
    //  sin esperar a que el usuario recargue la página)
    // ═══════════════════════════════════════════════════════════

    public static void marcarNotaVistaWeb(int notaId) {
        final MainActivity act = instance;
        if (act == null || act.myWebView == null) return;
        act.runOnUiThread(() -> {
            try {
                act.myWebView.evaluateJavascript(
                        "javascript:if(typeof marcarNotaVistaDesdeAndroid==='function') marcarNotaVistaDesdeAndroid(" + notaId + ");",
                        null);
            } catch (Exception e) {
                android.util.Log.e("Residencia", "Error marcarNotaVistaWeb", e);
            }
        });
    }

    public static void marcarRecordatorioVistoWeb(int recId) {
        final MainActivity act = instance;
        if (act == null || act.myWebView == null) return;
        act.runOnUiThread(() -> {
            try {
                act.myWebView.evaluateJavascript(
                        "javascript:if(typeof marcarRecordatorioVistoDesdeAndroid==='function') marcarRecordatorioVistoDesdeAndroid(" + recId + ");",
                        null);
            } catch (Exception e) {
                android.util.Log.e("Residencia", "Error marcarRecordatorioVistoWeb", e);
            }
        });
    }

    public static void marcarTareaVistaWeb(int mantenimientoId) {
        final MainActivity act = instance;
        if (act == null || act.myWebView == null) return;
        act.runOnUiThread(() -> {
            try {
                act.myWebView.evaluateJavascript(
                        "javascript:if(typeof marcarTareaVistaDesdeAndroid==='function') marcarTareaVistaDesdeAndroid(" + mantenimientoId + ");",
                        null);
            } catch (Exception e) {
                android.util.Log.e("Residencia", "Error marcarTareaVistaWeb", e);
            }
        });
    }

    // 🆕 Leer contadores de SharedPreferences y actualizar la persistente
    public static void actualizarPersistenteDesdePrefs(Context context) {
        try {
            SharedPreferences prefs = context.getSharedPreferences("contadores_persistente", Context.MODE_PRIVATE);
            int numNotas = prefs.getInt("num_notas", 0);
            int numRecs = prefs.getInt("num_recordatorios", 0);
            int numTareas = prefs.getInt("num_tareas", 0);

            if (numNotas + numRecs + numTareas == 0) {
                NotificationManager manager = (NotificationManager) context.getSystemService(Context.NOTIFICATION_SERVICE);
                if (manager != null) manager.cancel(800000);
                return;
            }

            NotificationManager manager = (NotificationManager) context.getSystemService(Context.NOTIFICATION_SERVICE);
            if (manager == null) return;

            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
                NotificationChannel canal = new NotificationChannel(
                        "residencia_pendientes",
                        "Pendientes (siempre visible)",
                        NotificationManager.IMPORTANCE_LOW);
                canal.setDescription("Resumen de pendientes (notas, recordatorios, tareas)");
                canal.setShowBadge(false);
                manager.createNotificationChannel(canal);
            }

            Intent abrirApp = new Intent(context, MainActivity.class);
            abrirApp.setFlags(Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_CLEAR_TOP);
            PendingIntent piApp = PendingIntent.getActivity(
                    context, 800001, abrirApp,
                    PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);

            Intent verNota = new Intent(context, MainActivity.class);
            verNota.setFlags(Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_CLEAR_TOP);
            verNota.putExtra("abrir_proxima_nota", true);
            PendingIntent piNota = PendingIntent.getActivity(
                    context, 800002, verNota,
                    PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);

            Intent verRec = new Intent(context, MainActivity.class);
            verRec.setFlags(Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_CLEAR_TOP);
            verRec.putExtra("abrir_pestana", "record");
            PendingIntent piRec = PendingIntent.getActivity(
                    context, 800003, verRec,
                    PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);

            Intent verTar = new Intent(context, MainActivity.class);
            verTar.setFlags(Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_CLEAR_TOP);
            verTar.putExtra("abrir_pestana", "mant");
            PendingIntent piTar = PendingIntent.getActivity(
                    context, 800004, verTar,
                    PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);

            String titulo = "📋 Pendientes";
            String texto = numNotas + " notas · " + numRecs + " recordatorios · " + numTareas + " tareas";

            NotificationCompat.Builder builder =
                    new NotificationCompat.Builder(context, "residencia_pendientes")
                            .setSmallIcon(R.drawable.ic_notification)
                            .setContentTitle(titulo)
                            .setContentText(texto)
                            .setStyle(new NotificationCompat.BigTextStyle().bigText(texto))
                            .setPriority(NotificationCompat.PRIORITY_LOW)
                            .setOngoing(true)
                            .setAutoCancel(false)
                            .setContentIntent(piApp)
                            .addAction(R.drawable.ic_visibility, "Próxima nota", piNota)
                            .addAction(R.drawable.ic_visibility, "Recordatorios", piRec)
                            .addAction(R.drawable.ic_visibility, "Tareas", piTar);

            manager.notify(800000, builder.build());
        } catch (Exception e) {
            android.util.Log.e("Residencia", "Error actualizarPersistenteDesdePrefs", e);
        }
    }

    public static boolean estaEnHorarioSilencio(Context context) {
        try {
            SharedPreferences prefs = context.getSharedPreferences("silenciar_horario", Context.MODE_PRIVATE);
            boolean activo = prefs.getBoolean("activo", false);
            if (!activo) return false;

            String desde = prefs.getString("desde", "22:00");
            String hasta = prefs.getString("hasta", "08:00");

            java.util.Calendar ahora = java.util.Calendar.getInstance();
            int horaActual = ahora.get(java.util.Calendar.HOUR_OF_DAY);
            int minActual = ahora.get(java.util.Calendar.MINUTE);

            String[] partesDesde = desde.split(":");
            String[] partesHasta = hasta.split(":");
            int horaDesde = Integer.parseInt(partesDesde[0]);
            int minDesde = partesDesde.length > 1 ? Integer.parseInt(partesDesde[1]) : 0;
            int horaHasta = Integer.parseInt(partesHasta[0]);
            int minHasta = partesHasta.length > 1 ? Integer.parseInt(partesHasta[1]) : 0;

            int minutosActual = horaActual * 60 + minActual;
            int minutosDesde = horaDesde * 60 + minDesde;
            int minutosHasta = horaHasta * 60 + minHasta;

            if (minutosDesde < minutosHasta) {
                return minutosActual >= minutosDesde && minutosActual < minutosHasta;
            } else {
                return minutosActual >= minutosDesde || minutosActual < minutosHasta;
            }
        } catch (Exception e) {
            android.util.Log.e("Residencia", "Error estaEnHorarioSilencio", e);
            return false;
        }
    }

    // ═══════════════════════════════════════════════════════════
    // HELPERS DE ALARMA EXACTA
    // ═══════════════════════════════════════════════════════════

    private void programarAlarma(Class<?> receiverClass, int id, String extraKey,
                                 String uuid, String titulo, String detalle,
                                 long timestampObjetivo, int requestOffset) {

        if (id <= 0) return;

        long ahora = System.currentTimeMillis();
        long cuando = (timestampObjetivo <= ahora) ? ahora + 2000 : timestampObjetivo;

        Intent intent = new Intent(this, receiverClass);
        intent.putExtra(extraKey, id);
        intent.putExtra("uuid", uuid == null ? "" : uuid);
        intent.putExtra("titulo", titulo == null ? "" : titulo);
        intent.putExtra("detalle", detalle == null ? "" : detalle);

        int requestCode = id + requestOffset;
        PendingIntent pi = PendingIntent.getBroadcast(
                this, requestCode, intent,
                PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);

        AlarmManager am = (AlarmManager) getSystemService(Context.ALARM_SERVICE);
        if (am == null) return;

        try {
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.S) {
                if (am.canScheduleExactAlarms()) {
                    am.setExactAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, cuando, pi);
                } else {
                    am.setAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, cuando, pi);
                    android.util.Log.w("Residencia", "Alarma inexacta (sin permiso exacto)");
                }
            } else if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.M) {
                am.setExactAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, cuando, pi);
            } else {
                am.setExact(AlarmManager.RTC_WAKEUP, cuando, pi);
            }

            guardarAlarmaEnPrefs(receiverClass, id, uuid, titulo, detalle, cuando);

            android.util.Log.d("Residencia", "Alarma programada ID=" + id +
                    " → " + new java.util.Date(cuando));
        } catch (Exception e) {
            android.util.Log.e("Residencia", "Error programando alarma ID=" + id, e);
        }
    }

    private void cancelarAlarma(Class<?> receiverClass, int id) {
        if (id <= 0) return;

        Intent intent = new Intent(this, receiverClass);
        PendingIntent pi = PendingIntent.getBroadcast(
                this, id, intent,
                PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);

        AlarmManager am = (AlarmManager) getSystemService(Context.ALARM_SERVICE);
        if (am != null) am.cancel(pi);

        NotificationManager nm = (NotificationManager) getSystemService(NOTIFICATION_SERVICE);
        if (nm != null) {
            nm.cancel(id);
            // ✅ FIX Bug 6: cancelar también la notificación real de notas (id + 100000)
            nm.cancel(id + 100000);
            // recordatorios (id + 300000)
            nm.cancel(id + 300000);
            // tareas (id + 400000)
            nm.cancel(id + 400000);
        }

        eliminarAlarmaDePrefs(receiverClass, id);
        android.util.Log.d("Residencia", "Alarma cancelada ID=" + id);
    }

    private void guardarAlarmaEnPrefs(Class<?> receiverClass, int id, String uuid,
                                      String titulo, String detalle, long ts) {
        try {
            String tipo = receiverClass.getSimpleName();
            SharedPreferences p = getSharedPreferences("alarmas_pendientes", MODE_PRIVATE);
            String json = p.getString("lista", "[]");
            org.json.JSONArray arr = new org.json.JSONArray(json);

            boolean encontrada = false;
            for (int i = 0; i < arr.length(); i++) {
                org.json.JSONObject obj = arr.getJSONObject(i);
                if (obj.getInt("id") == id && tipo.equals(obj.getString("tipo"))) {
                    obj.put("uuid", uuid == null ? "" : uuid);
                    obj.put("titulo", titulo == null ? "" : titulo);
                    obj.put("detalle", detalle == null ? "" : detalle);
                    obj.put("ts", ts);
                    encontrada = true;
                    break;
                }
            }
            if (!encontrada) {
                org.json.JSONObject nuevo = new org.json.JSONObject();
                nuevo.put("tipo", tipo);
                nuevo.put("id", id);
                nuevo.put("uuid", uuid == null ? "" : uuid);
                nuevo.put("titulo", titulo == null ? "" : titulo);
                nuevo.put("detalle", detalle == null ? "" : detalle);
                nuevo.put("ts", ts);
                arr.put(nuevo);
            }
            p.edit().putString("lista", arr.toString()).apply();
        } catch (Exception e) {
            android.util.Log.e("Residencia", "Error guardando alarma en prefs", e);
        }
    }

    private void eliminarAlarmaDePrefs(Class<?> receiverClass, int id) {
        try {
            String tipo = receiverClass.getSimpleName();
            SharedPreferences p = getSharedPreferences("alarmas_pendientes", MODE_PRIVATE);
            String json = p.getString("lista", "[]");
            org.json.JSONArray arr = new org.json.JSONArray(json);
            org.json.JSONArray nuevo = new org.json.JSONArray();
            for (int i = 0; i < arr.length(); i++) {
                org.json.JSONObject obj = arr.getJSONObject(i);
                if (!(obj.getInt("id") == id && tipo.equals(obj.getString("tipo")))) {
                    nuevo.put(obj);
                }
            }
            p.edit().putString("lista", nuevo.toString()).apply();
        } catch (Exception e) {
            android.util.Log.e("Residencia", "Error eliminando alarma de prefs", e);
        }
    }

    private void programarAlarmaNotificaciones() {
        try {
            AlarmManager alarmManager = (AlarmManager) getSystemService(Context.ALARM_SERVICE);
            Intent intent = new Intent(this, AlarmaNotificacionReceiver.class);
            PendingIntent pendingIntent = PendingIntent.getBroadcast(
                    this, 0, intent,
                    PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);

            long intervalo = 2 * 60 * 60 * 1000;
            long primeraVez = System.currentTimeMillis() + intervalo;

            if (alarmManager != null) {
                alarmManager.setInexactRepeating(
                        AlarmManager.RTC_WAKEUP,
                        primeraVez,
                        intervalo,
                        pendingIntent);
                android.util.Log.d("Residencia", "Alarma programada cada " + (intervalo / 1000 / 60 / 60) + " horas");
            }
        } catch (Exception e) {
            android.util.Log.e("Residencia", "Error programando alarma", e);
        }
    }

    @Override
    public void onBackPressed() {
        if (myWebView.canGoBack()) {
            myWebView.goBack();
        } else {
            super.onBackPressed();
        }
    }

    @Override
    public boolean onCreateOptionsMenu(Menu menu) {
        getMenuInflater().inflate(R.menu.main_menu, menu);
        return true;
    }

    @Override
    public boolean onOptionsItemSelected(MenuItem item) {
        if (item.getItemId() == R.id.action_set_ip) {
            showSetIpDialog();
            return true;
        }
        return super.onOptionsItemSelected(item);
    }

    private void showSetIpDialog() {
        AlertDialog.Builder builder = new AlertDialog.Builder(this);
        builder.setTitle("Configurar IP del PC");

        final EditText input = new EditText(this);
        input.setHint("Ej: 192.168.0.150");
        input.setText(prefs.getString(KEY_IP, ""));
        builder.setView(input);

        builder.setPositiveButton("Guardar", (dialog, which) -> {
            String ip = input.getText().toString().trim();
            if (!ip.isEmpty()) {
                prefs.edit().putString(KEY_IP, ip).apply();
                myWebView.evaluateJavascript("javascript:if(typeof setIpFromApp==='function') setIpFromApp('" + ip + "');", null);
                Toast.makeText(MainActivity.this, "IP guardada: " + ip, Toast.LENGTH_SHORT).show();
            }
        });
        builder.setNegativeButton("Cancelar", null);
        builder.show();
    }

    private void lanzarNotificacion(String titulo, String texto) {
        NotificationManager manager = (NotificationManager) getSystemService(NOTIFICATION_SERVICE);

        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
            NotificationChannel canal = new NotificationChannel(
                    "residencia_avisos",
                    "Avisos de residencia",
                    NotificationManager.IMPORTANCE_HIGH
            );
            canal.setDescription("Notificaciones de mantenimientos programados");
            manager.createNotificationChannel(canal);
        }

        NotificationCompat.Builder builder = new NotificationCompat.Builder(this, "residencia_avisos")
                .setSmallIcon(R.drawable.ic_notification)
                .setContentTitle(titulo)
                .setContentText(texto)
                .setPriority(NotificationCompat.PRIORITY_HIGH)
                .setAutoCancel(true);

        manager.notify((int) System.currentTimeMillis(), builder.build());
    }

    // Manejo de intents que abren la app desde una notificación
    private void handleNotificationIntent(Intent intent) {
        if (intent == null) return;

        long delay = isRunning ? 300 : 3000;

        // Abrir próxima nota pendiente
        boolean abrirProximaNota = intent.getBooleanExtra("abrir_proxima_nota", false);
        if (abrirProximaNota) {
            myWebView.postDelayed(() -> {
                myWebView.evaluateJavascript(
                        "javascript:if(typeof abrirProximaNotaPendiente==='function') abrirProximaNotaPendiente();", null);
            }, delay);
        }

        // Navegar a "Notas" y resaltar nota concreta
        String pestana = intent.getStringExtra("abrir_pestana");
        if ("notas".equals(pestana)) {
            int notaId = intent.getIntExtra("notaId", 0);
            myWebView.postDelayed(() -> {
                myWebView.evaluateJavascript(
                        "javascript:if(typeof irATodasLasNotas==='function') irATodasLasNotas();", null);
                if (notaId > 0) {
                    myWebView.postDelayed(() -> {
                        myWebView.evaluateJavascript(
                                "javascript:if(typeof irANotaDesdeInicio==='function') irANotaDesdeInicio(" + notaId + ");", null);
                    }, 300);
                }
            }, delay);
        }

        // Otra... (abrir modal de pausa custom) para notas
        String pausaCustom = intent.getStringExtra("abrir_pausa_custom");
        if ("notas".equals(pausaCustom)) {
            int notaId = intent.getIntExtra("notaId", 0);
            myWebView.postDelayed(() -> {
                if (notaId > 0) {
                    myWebView.evaluateJavascript(
                            "javascript:if(typeof irANotaDesdeInicio==='function') irANotaDesdeInicio(" + notaId + ");", null);
                }
                myWebView.postDelayed(() -> {
                    myWebView.evaluateJavascript(
                            "javascript:if(typeof abrirModalPausaCustom==='function') abrirModalPausaCustom('notas', " + notaId + ");", null);
                }, 300);
            }, delay);
        }

        // Recordatorios
        if ("record".equals(pestana)) {
            int recId = intent.getIntExtra("recordatorioId", 0);
            myWebView.postDelayed(() -> {
                myWebView.evaluateJavascript(
                        "javascript:if(typeof irATodosLosRecordatorios==='function') irATodosLosRecordatorios();", null);
                if (recId > 0) {
                    myWebView.postDelayed(() -> {
                        myWebView.evaluateJavascript(
                                "javascript:if(typeof irARecordatorioDesdeInicio==='function') irARecordatorioDesdeInicio(" + recId + ");", null);
                    }, 300);
                }
            }, delay);
        }

        // Otra... de recordatorio
        if ("recordatorio".equals(pausaCustom)) {
            int recId = intent.getIntExtra("recordatorioId", 0);
            myWebView.postDelayed(() -> {
                if (recId > 0) {
                    myWebView.evaluateJavascript(
                            "javascript:if(typeof irARecordatorioDesdeInicio==='function') irARecordatorioDesdeInicio(" + recId + ");", null);
                }
                myWebView.postDelayed(() -> {
                    myWebView.evaluateJavascript(
                            "javascript:if(typeof abrirModalPausaCustom==='function') abrirModalPausaCustom('recordatorio', " + recId + ");", null);
                }, 300);
            }, delay);
        }

        // ✅ FIX Bug 7: "Ver" de una tarea concreta (botón "Ver" en NotificacionTareaReceiver)
        int abrirTarea = intent.getIntExtra("abrir_tarea", 0);
        if (abrirTarea > 0) {
            myWebView.postDelayed(() -> {
                myWebView.evaluateJavascript(
                        "javascript:if(typeof irATareaDesdeInicio==='function') irATareaDesdeInicio(" + abrirTarea + ");", null);
            }, delay);
        }

        // Tareas: navegar a la pestaña Mantenimientos
        if ("mant".equals(pestana)) {
            int mantenimientoId = intent.getIntExtra("mantenimientoId", 0);
            myWebView.postDelayed(() -> {
                myWebView.evaluateJavascript(
                        "javascript:if(typeof _cambiarAPestanaMantenimientos==='function') _cambiarAPestanaMantenimientos();", null);
                if (mantenimientoId > 0) {
                    myWebView.postDelayed(() -> {
                        myWebView.evaluateJavascript(
                                "javascript:if(typeof irATareaDesdeInicio==='function') irATareaDesdeInicio(" + mantenimientoId + ");", null);
                    }, 300);
                }
            }, delay);
        }

        // ✅ FIX Bug 8: "Otra..." de tarea → abrir modal de pausa custom
        if ("tarea".equals(pausaCustom)) {
            int mantenimientoId = intent.getIntExtra("mantenimientoId", 0);
            myWebView.postDelayed(() -> {
                if (mantenimientoId > 0) {
                    myWebView.evaluateJavascript(
                            "javascript:if(typeof irATareaDesdeInicio==='function') irATareaDesdeInicio(" + mantenimientoId + ");", null);
                }
                myWebView.postDelayed(() -> {
                    myWebView.evaluateJavascript(
                            "javascript:if(typeof abrirModalPausaCustom==='function') abrirModalPausaCustom('tarea', " + mantenimientoId + ");", null);
                }, 300);
            }, delay);
        }
    }

    // ═══════════════════════════════════════════════════════════
// 🖨️ IMPRESIÓN NATIVA + FALLBACK CON 2 OPCIONES
// ═══════════════════════════════════════════════════════════
    private void imprimirHtmlNativo(String html, String titulo) {
        android.util.Log.d("Residencia", "imprimirHtmlNativo INICIO — titulo=" + titulo
                + " htmlLen=" + (html == null ? 0 : html.length()));

        try {
            if (html == null || html.trim().isEmpty()) {
                Toast.makeText(this, "No hay contenido para imprimir", Toast.LENGTH_SHORT).show();
                return;
            }

            final String tituloSeguro = (titulo == null || titulo.trim().isEmpty())
                    ? "Informe" : titulo.trim();

            final WebView printWebView = new WebView(this);
            printWebView.getSettings().setJavaScriptEnabled(false);
            printWebView.getSettings().setLoadWithOverviewMode(true);
            printWebView.getSettings().setUseWideViewPort(true);

            printWebView.setWebViewClient(new WebViewClient() {
                @Override
                public void onPageFinished(WebView view, String url) {
                    android.util.Log.d("Residencia", "onPageFinished del WebView de impresión");
                    try {
                        PrintManager printManager =
                                (PrintManager) getSystemService(Context.PRINT_SERVICE);

                        if (printManager == null) {
                            android.util.Log.e("Residencia", "PrintManager NULL → mostrar opciones");
                            mostrarOpcionesGuardarOCompartir(html, tituloSeguro);
                            return;
                        }

                        PrintDocumentAdapter adapter =
                                view.createPrintDocumentAdapter(tituloSeguro);

                        PrintAttributes atributos = new PrintAttributes.Builder()
                                .setMediaSize(PrintAttributes.MediaSize.ISO_A4)
                                .setResolution(new PrintAttributes.Resolution("pdf", "PDF", 600, 600))
                                .setMinMargins(PrintAttributes.Margins.NO_MARGINS)
                                .build();

                        printManager.print(tituloSeguro, adapter, atributos);
                        android.util.Log.d("Residencia", "PrintManager.print() llamado OK");

                    } catch (Exception e) {
                        android.util.Log.e("Residencia", "Error lanzando PrintManager", e);
                        mostrarOpcionesGuardarOCompartir(html, tituloSeguro);
                    }
                }

                @Override
                public void onReceivedError(WebView view, int errorCode,
                                            String description, String failingUrl) {
                    android.util.Log.e("Residencia",
                            "Error cargando HTML de impresión: " + description);
                    mostrarOpcionesGuardarOCompartir(html, tituloSeguro);
                }
            });

            printWebView.loadDataWithBaseURL(null, html, "text/HTML", "UTF-8", null);
            android.util.Log.d("Residencia", "loadDataWithBaseURL llamado");

        } catch (Exception e) {
            android.util.Log.e("Residencia", "Error en imprimirHtmlNativo", e);
            mostrarOpcionesGuardarOCompartir(html, titulo);
        }
    }

    // ═══════════════════════════════════════════════════════════
// 📋 DIÁLOGO CON 2 OPCIONES: GUARDAR o COMPARTIR
// ═══════════════════════════════════════════════════════════
    private void mostrarOpcionesGuardarOCompartir(String html, String titulo) {
        runOnUiThread(() -> {
            try {
                new AlertDialog.Builder(this)
                        .setTitle("Informe generado")
                        .setMessage("No se pudo abrir la impresión directa.\n\n" +
                                "¿Qué quieres hacer con el informe?")
                        .setPositiveButton("📥 Guardar en el móvil", (dialog, which) -> {
                            guardarHtmlEnDescargas(html, titulo);
                        })
                        .setNegativeButton("📤 Compartir", (dialog, which) -> {
                            compartirHtmlComoArchivo(html, titulo);
                        })
                        .setNeutralButton("Cancelar", null)
                        .setCancelable(true)
                        .show();
            } catch (Exception e) {
                android.util.Log.e("Residencia", "Error mostrando diálogo de opciones", e);
            }
        });
    }

    // ═══════════════════════════════════════════════════════════
// 📥 GUARDAR EL HTML EN DESCARGAS
// ═══════════════════════════════════════════════════════════
    private void guardarHtmlEnDescargas(String html, String titulo) {
        try {
            String nombreSeguro = (titulo == null || titulo.trim().isEmpty())
                    ? "Informe" : titulo.trim();
            nombreSeguro = nombreSeguro.replaceAll("[^a-zA-Z0-9áéíóúÁÉÍÓÚñÑ _-]", "_");
            if (nombreSeguro.length() > 50) nombreSeguro = nombreSeguro.substring(0, 50);
            String nombreArchivo = nombreSeguro + ".html";

            // API 29+ → MediaStore (no requiere permisos)
            // API < 29 → carpeta pública Downloads (requiere WRITE_EXTERNAL_STORAGE)
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.Q) {
                android.content.ContentValues values = new android.content.ContentValues();
                values.put(android.provider.MediaStore.MediaColumns.DISPLAY_NAME, nombreArchivo);
                values.put(android.provider.MediaStore.MediaColumns.MIME_TYPE, "text/html");
                values.put(android.provider.MediaStore.MediaColumns.RELATIVE_PATH,
                        android.os.Environment.DIRECTORY_DOWNLOADS);

                Uri uri = getContentResolver().insert(
                        android.provider.MediaStore.Downloads.EXTERNAL_CONTENT_URI, values);

                if (uri != null) {
                    java.io.OutputStream os = getContentResolver().openOutputStream(uri);
                    os.write(html.getBytes("UTF-8"));
                    os.close();
                    Toast.makeText(this,
                            "Informe guardado en Descargas: " + nombreArchivo,
                            Toast.LENGTH_LONG).show();
                    android.util.Log.d("Residencia", "Guardado en MediaStore: " + uri);
                } else {
                    throw new Exception("No se pudo crear el archivo en MediaStore");
                }
            } else {
                File downloads = android.os.Environment
                        .getExternalStoragePublicDirectory(android.os.Environment.DIRECTORY_DOWNLOADS);
                if (!downloads.exists()) downloads.mkdirs();
                File archivo = new File(downloads, nombreArchivo);
                FileOutputStream fos = new FileOutputStream(archivo);
                fos.write(html.getBytes("UTF-8"));
                fos.close();
                Toast.makeText(this,
                        "Informe guardado en: " + archivo.getAbsolutePath(),
                        Toast.LENGTH_LONG).show();
                android.util.Log.d("Residencia", "Guardado en: " + archivo.getAbsolutePath());
            }

        } catch (Exception e) {
            android.util.Log.e("Residencia", "Error guardando HTML", e);
            Toast.makeText(this,
                    "No se pudo guardar el informe: " + e.getMessage(),
                    Toast.LENGTH_LONG).show();
        }
    }

    // ═══════════════════════════════════════════════════════════
// 📤 COMPARTIR EL HTML COMO ARCHIVO
// ═══════════════════════════════════════════════════════════
    private void compartirHtmlComoArchivo(String html, String titulo) {
        try {
            String nombreSeguro = (titulo == null || titulo.trim().isEmpty())
                    ? "Informe" : titulo.trim();
            nombreSeguro = nombreSeguro.replaceAll("[^a-zA-Z0-9áéíóúÁÉÍÓÚñÑ _-]", "_");
            if (nombreSeguro.length() > 50) nombreSeguro = nombreSeguro.substring(0, 50);

            File cacheDir = new File(getCacheDir(), "informes");
            if (!cacheDir.exists()) cacheDir.mkdirs();

            File archivo = new File(cacheDir, nombreSeguro + ".html");
            FileOutputStream fos = new FileOutputStream(archivo);
            fos.write(html.getBytes("UTF-8"));
            fos.close();

            Uri uri = androidx.core.content.FileProvider.getUriForFile(
                    this,
                    getPackageName() + ".fileprovider",
                    archivo);

            Intent intent = new Intent(Intent.ACTION_SEND);
            intent.setType("text/html");
            intent.putExtra(Intent.EXTRA_STREAM, uri);
            intent.putExtra(Intent.EXTRA_SUBJECT, titulo);
            intent.putExtra(Intent.EXTRA_TEXT,
                    "Informe generado desde la app Residencia.\n" +
                            "Ábrelo en Chrome o en un visor de PDF para imprimirlo o guardarlo.");
            intent.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION);

            startActivity(Intent.createChooser(intent, "Compartir informe"));
            android.util.Log.d("Residencia", "Intent de compartir lanzado");

        } catch (Exception e) {
            android.util.Log.e("Residencia", "Error compartiendo HTML", e);
            Toast.makeText(this,
                    "No se pudo compartir el informe: " + e.getMessage(),
                    Toast.LENGTH_LONG).show();
        }
    }
}