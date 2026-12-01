function normalizarColor(color) {
    var valor = typeof color === "string" ? color.toLowerCase() : "azul";
    if (valor === "rojo") return "Rojo";
    if (valor === "verde") return "Verde";
    if (valor === "amarillo") return "Amarillo";
    return "Azul";
}

function enteroSeguro(valor, predeterminado) {
    var numero = parseInt(valor, 10);
    return isNaN(numero) ? predeterminado : Math.max(0, numero);
}

function leerDatosFinales() {
    var resultado = server.GetUserData({
        PlayFabId: currentPlayerId,
        Keys: ["Nivel", "Kills", "Muertes", "ColorPersonaje"]
    });
    var datos = resultado.Data || {};
    return {
        nivel: datos.Nivel ? enteroSeguro(datos.Nivel.Value, 1) : 1,
        kills: datos.Kills ? enteroSeguro(datos.Kills.Value, 0) : 0,
        muertes: datos.Muertes ? enteroSeguro(datos.Muertes.Value, 0) : 0,
        colorPersonaje: datos.ColorPersonaje
            ? normalizarColor(datos.ColorPersonaje.Value)
            : "Azul",
        dataVersion: resultado.DataVersion || 0
    };
}

function guardarDatosFinales(datos, mensaje) {
    var resultado = server.UpdateUserData({
        PlayFabId: currentPlayerId,
        Data: {
            Nivel: String(Math.max(1, datos.nivel)),
            Kills: String(Math.max(0, datos.kills)),
            Muertes: String(Math.max(0, datos.muertes)),
            ColorPersonaje: normalizarColor(datos.colorPersonaje)
        },
        Permission: "Private"
    });

    datos.mensaje = mensaje;
    datos.dataVersion = resultado.DataVersion || datos.dataVersion || 0;
    log.info(mensaje, datos);
    return datos;
}

handlers.helloWorld = function (args, context) {
    args = args || {};
    var texto = typeof args.texto === "string" ? args.texto : "";
    var numero = typeof args.numero === "number" ? args.numero : 0;
    var activo = typeof args.activo === "boolean" ? args.activo : false;

    var textoModificado = texto + " - procesado en CloudScript";
    var numeroModificado = (numero * 2) + 5;
    var activoModificado = !activo;
    var mensaje = "Texto: " + textoModificado +
        " | Número: " + numeroModificado +
        " | Activo: " + activoModificado;

    log.info(mensaje);
    return {
        mensaje: mensaje,
        texto: textoModificado,
        numero: numeroModificado,
        activo: activoModificado
    };
};

handlers.obtenerDatosFinales = function (args, context) {
    var datos = leerDatosFinales();
    datos.mensaje = "Datos finales cargados correctamente.";
    log.info(datos.mensaje, datos);
    return datos;
};

handlers.guardarColorPersonaje = function (args, context) {
    args = args || {};
    var datos = leerDatosFinales();
    datos.colorPersonaje = normalizarColor(args.colorPersonaje);
    return guardarDatosFinales(datos, "Color del personaje actualizado.");
};

handlers.actualizarProgresoFinal = function (args, context) {
    args = args || {};
    var datos = leerDatosFinales();
    var killsConseguidas = enteroSeguro(args.killsConseguidas, 0);
    var muertesSufridas = enteroSeguro(args.muertesSufridas, 0);

    datos.kills += killsConseguidas;
    datos.muertes += muertesSufridas;
    datos.nivel = 1 + Math.floor(datos.kills / 5);

    return guardarDatosFinales(
        datos,
        "Resultado guardado: +" + killsConseguidas + " kills y +" +
            muertesSufridas + " muertes.");
};
