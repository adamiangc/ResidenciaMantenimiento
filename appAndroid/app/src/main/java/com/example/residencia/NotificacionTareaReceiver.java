package com.example.residencia;

import android.app.PendingIntent;
import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;

public class NotificacionTareaReceiver extends BroadcastReceiver {

    private static final int ID_OFFSET = 400000;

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
            int mantenimientoId = intent.getIntExtra("mantenimientoId", 0);
            String uuid = intent.getStringExtra("uuid");

            if (titulo == null) titulo = "Tarea";
            if (detalle == null) detalle = "";

            mostrarNotificacion(context, mantenimientoId, uuid, titulo, detalle);
        } catch (Exception e) {
            android.util.Log.e("Residencia", "Error NotificacionTareaReceiver", e);
        }
    }

    private void mostrarNotificacion(Context context, int mantenimientoId, String uuid,
                                     String titulo, String detalle) {
        NotificacionBuilder.crearCanal(context,
                NotificacionBuilder.CANAL_TAREAS,
                "Tareas",
                "Tareas de mantenimiento");

        int notifId = mantenimientoId > 0
                ? mantenimientoId + ID_OFFSET
                : (int) (System.currentTimeMillis() % 100000) + ID_OFFSET;

        // Abrir app
        Intent abrirApp = new Intent(context, MainActivity.class);
        abrirApp.setFlags(Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_CLEAR_TOP);
        abrirApp.putExtra("abrir_pestana", "mant");
        abrirApp.putExtra("mantenimientoId", mantenimientoId);
        PendingIntent piApp = PendingIntent.getActivity(
                context, notifId, abrirApp,
                PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);

        // Botón 30m
        Intent pausa30 = new Intent(context, AccionTareaReceiver.class);
        pausa30.setAction("PAUSAR_30M");
        pausa30.putExtra("mantenimientoId", mantenimientoId);
        PendingIntent piPausa30 = PendingIntent.getBroadcast(
                context, notifId + 1, pausa30,
                PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);

        // Botón 2h
        Intent pausa2h = new Intent(context, AccionTareaReceiver.class);
        pausa2h.setAction("PAUSAR_2H");
        pausa2h.putExtra("mantenimientoId", mantenimientoId);
        PendingIntent piPausa2h = PendingIntent.getBroadcast(
                context, notifId + 2, pausa2h,
                PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);

        // Botón Mañana
        Intent silenciar = new Intent(context, AccionTareaReceiver.class);
        silenciar.setAction("SILENCIAR_MANANA");
        silenciar.putExtra("mantenimientoId", mantenimientoId);
        PendingIntent piSilenciar = PendingIntent.getBroadcast(
                context, notifId + 3, silenciar,
                PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);

        // Botón Otra... → abre modal de pausa custom
        Intent pausaCustom = new Intent(context, MainActivity.class);
        pausaCustom.setFlags(Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_CLEAR_TOP);
        pausaCustom.putExtra("abrir_pausa_custom", "tarea");
        pausaCustom.putExtra("mantenimientoId", mantenimientoId);
        PendingIntent piPausaCustom = PendingIntent.getActivity(
                context, notifId + 4, pausaCustom,
                PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);

        // Botón Ver (abre app en la tarea)
        Intent ver = new Intent(context, MainActivity.class);
        ver.setFlags(Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_CLEAR_TOP);
        ver.putExtra("abrir_tarea", mantenimientoId);
        PendingIntent piVer = PendingIntent.getActivity(
                context, notifId + 5, ver,
                PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);

        // Botón OK (marcar visto)
        Intent visto = new Intent(context, AccionTareaReceiver.class);
        visto.setAction("MARCAR_VISTO");
        visto.putExtra("mantenimientoId", mantenimientoId);
        PendingIntent piVisto = PendingIntent.getBroadcast(
                context, notifId + 6, visto,
                PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE);

        NotificacionBuilder.mostrar(context, notifId,
                NotificacionBuilder.CANAL_TAREAS,
                titulo, detalle, piApp, "grupo_tareas",
                new NotificacionBuilder.Accion(R.drawable.ic_pause, "30m", piPausa30),
                new NotificacionBuilder.Accion(R.drawable.ic_pause, "2h", piPausa2h),
                new NotificacionBuilder.Accion(R.drawable.ic_bell_off, "Mañana", piSilenciar),
                new NotificacionBuilder.Accion(R.drawable.ic_clock, "Otra...", piPausaCustom),
                new NotificacionBuilder.Accion(R.drawable.ic_visibility, "Ver", piVer),
                new NotificacionBuilder.Accion(R.drawable.ic_visibility, "OK", piVisto)
        );
    }
}