// HairFlow - Mapa interactivo con Leaflet y OpenStreetMap
(function () {
    "use strict";

    // Configurar ruta base de imágenes de Leaflet
    if (typeof L !== "undefined") {
        L.Icon.Default.imagePath = "/lib/leaflet/images/";
    }

    var mapElement = document.getElementById("mapa-hairflow");
    if (!mapElement) return;

    var dataElement = document.getElementById("map-branches-json");
    var branches = [];
    if (dataElement) {
        try {
            branches = JSON.parse(dataElement.textContent || "[]");
        } catch (e) {
            console.error("Error al procesar datos del mapa:", e);
        }
    }

    function hasValidCoordinates(branch) {
        if (!branch || branch.latitud === null || branch.latitud === undefined ||
            branch.longitud === null || branch.longitud === undefined) {
            return false;
        }

        var lat = Number(branch.latitud);
        var lon = Number(branch.longitud);
        return Number.isFinite(lat) && Number.isFinite(lon) &&
            lat >= -90 && lat <= 90 && lon >= -180 && lon <= 180;
    }

    branches = branches.filter(hasValidCoordinates);
    if (branches.length === 0) {
        mapElement.hidden = true;
        var noMarkersMessage = document.getElementById("mapa-no-markers");
        if (noMarkersMessage) noMarkersMessage.hidden = false;
        return;
    }

    // Inicializar mapa centrado en La Paz por defecto
    var defaultCenter = [-16.5000, -68.1500];
    var defaultZoom = 13;
    var map = L.map("mapa-hairflow").setView(defaultCenter, defaultZoom);

    // Teselas OpenStreetMap con atribución conforme a sus políticas
    L.tileLayer("https://tile.openstreetmap.org/{z}/{x}/{y}.png", {
        maxZoom: 19,
        attribution: '&copy; <a href="https://www.openstreetmap.org/copyright" target="_blank" rel="noopener">OpenStreetMap</a> contributors'
    }).addTo(map);

    var markersMap = {};
    var bounds = [];
    var userLocationMarker = null;

    // Función segura para construir el contenido del popup mediante nodos DOM
    function buildPopupContent(branch) {
        var container = document.createElement("div");

        var title = document.createElement("h3");
        title.textContent = branch.barberiaNombre + " · " + branch.sucursalNombre;
        container.appendChild(title);

        var address = document.createElement("p");
        var addrText = branch.direccion;
        if (branch.zona) addrText += ", " + branch.zona;
        addrText += ", " + branch.ciudad;
        address.textContent = addrText;
        container.appendChild(address);

        if (branch.telefono) {
            var tel = document.createElement("p");
            tel.textContent = "Teléfono: " + branch.telefono;
            container.appendChild(tel);
        }

        var ratingP = document.createElement("p");
        if (branch.calificacion !== null && branch.calificacion !== undefined) {
            ratingP.textContent = "★ " + Number(branch.calificacion).toFixed(1) + "/5 (" + branch.opiniones + " opiniones)";
        } else {
            ratingP.textContent = "Sin valoraciones aún";
        }
        container.appendChild(ratingP);

        if (branch.servicios && branch.servicios.length > 0) {
            var servP = document.createElement("p");
            servP.textContent = "Servicios: " + branch.servicios.join(", ");
            container.appendChild(servP);
        }

        var actions = document.createElement("div");
        actions.className = "popup-actions";

        var btnReservar = document.createElement("a");
        btnReservar.className = "btn btn-primary";
        btnReservar.href = "/Reservas/Create?sucursalId=" + encodeURIComponent(branch.idSucursal);
        btnReservar.textContent = "Reservar cita";
        actions.appendChild(btnReservar);

        var btnDetalles = document.createElement("a");
        btnDetalles.className = "btn btn-secondary";
        btnDetalles.href = "/Catalog/Details/" + encodeURIComponent(branch.idBarberia);
        btnDetalles.textContent = "Ver barbería";
        actions.appendChild(btnDetalles);

        var btnDisp = document.createElement("a");
        btnDisp.className = "btn btn-secondary";
        btnDisp.href = "/Disponibilidad?sucursalId=" + encodeURIComponent(branch.idSucursal);
        btnDisp.textContent = "Disponibilidad";
        actions.appendChild(btnDisp);

        container.appendChild(actions);
        return container;
    }

    // Agregar marcadores para cada sucursal que tiene coordenadas válidas
    branches.forEach(function (branch) {
        var lat = Number(branch.latitud);
        var lon = Number(branch.longitud);
        var marker = L.marker([lat, lon]).addTo(map);
        marker.bindPopup(function () {
            return buildPopupContent(branch);
        });
        markersMap[branch.idSucursal] = marker;
        bounds.push([lat, lon]);
    });

    // Si existen marcadores, ajustar la vista del mapa a ellos
    if (bounds.length > 0) {
        if (bounds.length === 1) {
            map.setView(bounds[0], 15);
        } else {
            map.fitBounds(bounds, { padding: [30, 30] });
        }
    }

    // Interacción desde las tarjetas laterales: centrar y abrir popup
    var cards = document.querySelectorAll(".branch-map-card[data-branch-id]");
    cards.forEach(function (card) {
        card.addEventListener("click", function (e) {
            if (e.target.tagName.toLowerCase() === "a" || e.target.tagName.toLowerCase() === "button") return;
            var branchId = card.getAttribute("data-branch-id");
            var marker = markersMap[branchId];
            if (marker) {
                map.setView(marker.getLatLng(), 16);
                marker.openPopup();
            }
        });
    });

    // Fórmula de Haversine para cálculo de distancia en km
    function haversineKm(lat1, lon1, lat2, lon2) {
        var R = 6371;
        var dLat = (lat2 - lat1) * Math.PI / 180;
        var dLon = (lon2 - lon1) * Math.PI / 180;
        var a = Math.sin(dLat / 2) * Math.sin(dLat / 2) +
                Math.cos(lat1 * Math.PI / 180) * Math.cos(lat2 * Math.PI / 180) *
                Math.sin(dLon / 2) * Math.sin(dLon / 2);
        var c = 2 * Math.atan2(Math.sqrt(a), Math.sqrt(1 - a));
        return R * c;
    }

    // Geolocalización del navegador: exclusivamente bajo demanda del usuario
    var btnGeoloc = document.getElementById("btn-geolocalizacion");
    var statusGeoloc = document.getElementById("geolocalizacion-estado");

    if (btnGeoloc) {
        btnGeoloc.addEventListener("click", function () {
            if (!navigator.geolocation) {
                if (statusGeoloc) {
                    statusGeoloc.textContent = "Tu navegador no soporta geolocalización. Puedes buscar por nombre o servicio.";
                    statusGeoloc.className = "alert alert-warning";
                    statusGeoloc.hidden = false;
                }
                return;
            }

            if (statusGeoloc) {
                statusGeoloc.textContent = "Solicitando permiso de ubicación...";
                statusGeoloc.className = "alert";
                statusGeoloc.hidden = false;
            }

            navigator.geolocation.getCurrentPosition(
                function (position) {
                    var uLat = position.coords.latitude;
                    var uLon = position.coords.longitude;

                    if (userLocationMarker) {
                        map.removeLayer(userLocationMarker);
                    }

                    // Marcador especial para el usuario
                    userLocationMarker = L.circleMarker([uLat, uLon], {
                        radius: 8,
                        fillColor: "#C6A667",
                        color: "#FFFFFF",
                        weight: 2,
                        opacity: 1,
                        fillOpacity: 0.9
                    }).addTo(map);

                    userLocationMarker.bindPopup("<strong>Tu ubicación aproximada</strong>").openPopup();
                    map.setView([uLat, uLon], 14);

                    if (statusGeoloc) {
                        statusGeoloc.textContent = "Ubicación detectada. Calculando sucursales más cercanas en línea recta.";
                        statusGeoloc.className = "alert alert-success";
                        statusGeoloc.hidden = false;
                    }

                    // Calcular distancias y actualizar tarjetas en pantalla
                    branches.forEach(function (b) {
                        if (hasValidCoordinates(b)) {
                            b.distanciaKm = haversineKm(uLat, uLon, Number(b.latitud), Number(b.longitud));
                        }
                    });

                    // Actualizar etiquetas de distancia en tarjetas
                    cards.forEach(function (card) {
                        var id = Number(card.getAttribute("data-branch-id"));
                        var branch = branches.find(function (b) { return b.idSucursal === id; });
                        if (branch && branch.distanciaKm !== undefined) {
                            var distEl = card.querySelector(".branch-distance");
                            if (distEl) {
                                distEl.textContent = "A " + branch.distanciaKm.toFixed(2) + " km de ti";
                                distEl.hidden = false;
                            }
                        }
                    });
                },
                function (error) {
                    if (statusGeoloc) {
                        var msg = "No se pudo acceder a tu ubicación. ";
                        if (error.code === error.PERMISSION_DENIED) {
                            msg += "Permiso no concedido. Puedes buscar manualmente por nombre o servicio.";
                        } else if (error.code === error.TIMEOUT) {
                            msg += "Tiempo de espera agotado.";
                        } else {
                            msg += "Error de posicionamiento.";
                        }
                        statusGeoloc.textContent = msg;
                        statusGeoloc.className = "alert alert-warning";
                        statusGeoloc.hidden = false;
                    }
                },
                { enableHighAccuracy: true, timeout: 10000, maximumAge: 60000 }
            );
        });
    }
})();
