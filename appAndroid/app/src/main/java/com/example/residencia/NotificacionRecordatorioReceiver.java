package com.example.residencia;

import android.app.PendingIntent;
import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;

public class NotificacionRecordatorioReceiver extends BroadcastReceiver {

    private static final int ID_OFFSET = 300000;

    @Override
    public void onReceive(Context context, Intent intent) {
        try {
            // 🆕 Comprobar horario de silencio
            if (MainActivity.estaEnHorarioSilencio(context)) {
                android.util.Log.d("Residencia", "Silencio activo, no se muestra notificación");
                return;
            }
            String titulo = intent.getStringExtra("titulo");
            String detalle = intent.getStringExtra("detalle");
            int recordatorioId = intent.getIntExtra("recordatorioId", 0);
            String uuid = intent.getStringExtra("uuid");

            if (titulo == null) titulo = "Recordatorio";
            if (detalle == null) detalle = "";

            mostrarNotificacion(context, recordatorioId, uuid, titulo, detalle);
        } catch (Exception e) {
            android.util.Log.e("Residencia", "Error NotificacionRecordatorioReceiver", e);
        }
    }

    private void mostrarNotificacion(Context context, int recordatorioId, String uuid,
                                     String titulo, String detalle) {
        NotificacionBuilder.crearCanal(context,
                NotificacionBuilder.CANAL_RECORDATORIOS,
                "Recordatorios",
                "Recordatorios preventivos");

        int notifId = recordatorioId > 0
                ? recordatorioId + ID_OFFSET
                : (int) (System.currentTimeMillis() % 100000) + ID_OFFSET;

        // Abrir app
        Intent abrirApp = new Intent(context, MainActivity.class);
        abrirApp.setFlags(Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_CLEAR_TOP);
        abrirApp.putExtra("abrir_pestana", "record");
        abrirApp.putExtra("recordatorioId", recordatorioId);
        PendingIntent piApp = PendingIntent.getActivity(
                context, notifId, abrirApp,
                PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);

        // Botón 30m
        Intent pausa30 = new Intent(context, AccionRecordatorioReceiver.class);
        pausa30.setAction("PAUSAR_30M");
        pausa30.putExtra("recordatorioId", recordatorioId);
        PendingIntent piPausa30 = PendingIntent.getBroadcast(
                context, notifId + 1, pausa30,
                PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);

        // Botón 2h
        Intent pausa2h = new Intent(context, AccionRecordatorioReceiver.class);
        pausa2h.setAction("PAUSAR_2H");
        pausa2h.putExtra("recordatorioId", recordatorioId);
        PendingIntent piPausa2h = PendingIntent.getBroadcast(
                context, notifId + 2, pausa2h,
                PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);

        // Botón Mañana
        Intent silenciar = new Intent(context, AccionRecordatorioReceiver.class);
        silenciar.setAction("SILENCIAR_MANANA");
        silenciar.putExtra("recordatorioId", recordatorioId);
        PendingIntent piSilenciar = PendingIntent.getBroadcast(
                context, notifId + 3, silenciar,
                PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);

        // 🆕 Botón Otra... → abre modal de pausa custom
        Intent pausaCustom = new Intent(context, MainActivity.class);
        pausaCustom.setFlags(Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_CLEAR_TOP);
        pausaCustom.putExtra("abrir_pausa_custom", "recordatorio");
        pausaCustom.putExtra("recordatorioId", recordatorioId);
        PendingIntent piPausaCustom = PendingIntent.getActivity(
                context, notifId + 4, pausaCustom,
                PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);

        // 🆕 Botón OK (marcar visto)
        Intent visto = new Intent(context, AccionRecordatorioReceiver.class);
        visto.setAction("MARCAR_VISTO");
        visto.putExtra("recordatorioId", recordatorioId);
        PendingIntent piVisto = PendingIntent.getBroadcast(
                context, notifId + 5, visto,
                PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);

        NotificacionBuilder.mostrar(context, notifId,
                NotificacionBuilder.CANAL_RECORDATORIOS,
                titulo, detalle, piApp, "grupo_recordatorios",
                new NotificacionBuilder.Accion(R.drawable.ic_pause, "30m", piPausa30),
                new NotificacionBuilder.Accion(R.drawable.ic_pause, "2h", piPausa2h),
                new NotificacionBuilder.Accion(R.drawable.ic_bell_off, "Mañana", piSilenciar),
                new NotificacionBuilder.Accion(R.drawable.ic_clock, "Otra...", piPausaCustom),
                new NotificacionBuilder.Accion(R.drawable.ic_visibility, "OK", piVisto)
        );
    }
}