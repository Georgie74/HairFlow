// HairFlow - Editor de coordenadas para sucursal con Leaflet
(function () {
    "use strict";

    if (typeof L !== "undefined") {
        L.Icon.Default.imagePath = "/lib/leaflet/images/";
    }

    var mapEl = document.getElementById("mapa-editor");
    if (!mapEl) return;

    var latInput = document.querySelector('input[name="Latitud"]');
    var lonInput = document.querySelector('input[name="Longitud"]');
    if (!latInput || !lonInput) return;

    var defaultLat = -16.5000;
    var defaultLon = -68.1500;
    var defaultZoom = 13;

    var initialLat = parseFloat(latInput.value);
    var initialLon = parseFloat(lonInput.value);
    var hasInitialCoords = !isNaN(initialLat) && !isNaN(initialLon);

    var center = hasInitialCoords ? [initialLat, initialLon] : [defaultLat, defaultLon];
    var zoom = hasInitialCoords ? 15 : defaultZoom;

    var map = L.map("mapa-editor").setView(center, zoom);

    L.tileLayer("https://tile.openstreetmap.org/{z}/{x}/{y}.png", {
        maxZoom: 19,
        attribution: '&copy; <a href="https://www.openstreetmap.org/copyright" target="_blank" rel="noopener">OpenStreetMap</a> contributors'
    }).addTo(map);

    var marker = null;

    function updateInputs(lat, lon) {
        latInput.value = lat.toFixed(7);
        lonInput.value = lon.toFixed(7);
    }

    function setMarker(lat, lon) {
        if (marker) {
            marker.setLatLng([lat, lon]);
        } else {
            marker = L.marker([lat, lon], { draggable: true }).addTo(map);
            marker.on("dragend", function (e) {
                var pos = e.target.getLatLng();
                updateInputs(pos.lat, pos.lng);
            });
        }
    }

    if (hasInitialCoords) {
        setMarker(initialLat, initialLon);
    }

    map.on("click", function (e) {
        setMarker(e.latlng.lat, e.latlng.lng);
        updateInputs(e.latlng.lat, e.latlng.lng);
    });

    var clearBtn = document.getElementById("btn-limpiar-coords");
    if (clearBtn) {
        clearBtn.addEventListener("click", function (e) {
            e.preventDefault();
            latInput.value = "";
            lonInput.value = "";
            if (marker) {
                map.removeLayer(marker);
                marker = null;
            }
        });
    }
})();
