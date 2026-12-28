package com.example.residencia;

import android.app.PendingIntent;
import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;

public class NotificacionNotaReceiver extends BroadcastReceiver {

    // ✅ FIX Bug 5: notifId = notaId + 100000 (coincide con MainActivity.cancelarAlarma)
    private static final int NOTIF_OFFSET = 100000;

    @Override
    public void onReceive(Context context, Intent intent) {
        try {
            // Comprobar horario de silencio
            if (MainActivity.estaEnHorarioSilencio(context)) {
                android.util.Log.d("Residencia", "Silencio activo, no se muestra notificación");
                return;
            }

            String titulo = intent.getStringExtra("titulo");
            String detalle = intent.getStringExtra("detalle");
            int notaId = intent.getIntExtra("notaId", 0);
            String uuid = intent.getStringExtra("uuid");

            if (titulo == null) titulo = "Nota";
            if (detalle == null) detalle = "";

            mostrarNotificacion(context, notaId, uuid, titulo, detalle);
        } catch (Exception e) {
            android.util.Log.e("Residencia", "Error NotificacionNotaReceiver", e);
        }
    }

    private void mostrarNotificacion(Context context, int notaId, String uuid,
                                     String titulo, String detalle) {
        // Canal
        NotificacionBuilder.crearCanal(context,
                NotificacionBuilder.CANAL_NOTAS,
                "Notas",
                "Notificaciones individuales de notas");

        // ✅ FIX Bug 5: notifId = notaId + 100000
        int notifId = notaId > 0
                ? notaId + NOTIF_OFFSET
                : (int) (System.currentTimeMillis() % 100000) + NOTIF_OFFSET;

        // Abrir app
        Intent abrirApp = new Intent(context, MainActivity.class);
        abrirApp.setFlags(Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_CLEAR_TOP);
        abrirApp.putExtra("abrir_pestana", "notas");
        abrirApp.putExtra("notaId", notaId);
        PendingIntent piApp = PendingIntent.getActivity(
                context, notifId, abrirApp,
                PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);

        // Botón 30m
        Intent pausa30 = new Intent(context, AccionNotaReceiver.class);
        pausa30.setAction("PAUSAR_30M");
        pausa30.putExtra("notaId", notaId);
        PendingIntent piPausa30 = PendingIntent.getBroadcast(
                context, notifId + 1, pausa30,
                PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);

        // Botón 2h
        Intent pausa2h = new Intent(context, AccionNotaReceiver.class);
        pausa2h.setAction("PAUSAR_2H");
        pausa2h.putExtra("notaId", notaId);
        PendingIntent piPausa2h = PendingIntent.getBroadcast(
                context, notifId + 2, pausa2h,
                PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);

        // Botón Mañana
        Intent silenciar = new Intent(context, AccionNotaReceiver.class);
        silenciar.setAction("SILENCIAR_MANANA");
        silenciar.putExtra("notaId", notaId);
        PendingIntent piSilenciar = PendingIntent.getBroadcast(
                context, notifId + 3, silenciar,
                PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);

        // Botón Otra...
        Intent pausaCustom = new Intent(context, MainActivity.class);
        pausaCustom.setFlags(Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_CLEAR_TOP);
        pausaCustom.putExtra("abrir_pausa_custom", "notas");
        pausaCustom.putExtra("notaId", notaId);
        PendingIntent piPausaCustom = PendingIntent.getActivity(
                context, notifId + 4, pausaCustom,
                PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);

        // Botón OK (marcar visto)
        Intent visto = new Intent(context, AccionNotaReceiver.class);
        visto.setAction("MARCAR_VISTO");
        visto.putExtra("notaId", notaId);
        PendingIntent piVisto = PendingIntent.getBroadcast(
                context, notifId + 5, visto,
                PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);

        // Mostrar con el helper
        NotificacionBuilder.mostrar(context, notifId,
                NotificacionBuilder.CANAL_NOTAS,
                titulo, detalle, piApp, "grupo_notas",
                new NotificacionBuilder.Accion(R.drawable.ic_pause, "30m", piPausa30),
                new NotificacionBuilder.Accion(R.drawable.ic_pause, "2h", piPausa2h),
                new NotificacionBuilder.Accion(R.drawable.ic_bell_off, "Mañana", piSilenciar),
                new NotificacionBuilder.Accion(R.drawable.ic_clock, "Otra...", piPausaCustom),
                new NotificacionBuilder.Accion(R.drawable.ic_visibility, "OK", piVisto)
        );
    }
}