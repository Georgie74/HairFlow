import os
"""Pruebas sin BD sobre HTTPS local. Ejecutar con HairFlow en https://localhost:7143.
El certificado local puede no estar confiado; solo este cliente de pruebas omite su validación.
No usar este cliente contra servidores remotos. Esperar una ventana nueva del rate limiter.
"""
import urllib.request
import urllib.error
import ssl
class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, *args): return None
op = urllib.request.build_opener(urllib.request.HTTPSHandler(context=ssl._create_unverified_context()), NoRedirect())
def request(path, data=None):
    try: response = op.open(urllib.request.Request(os.environ.get("HAIRFLOW_TEST_BASE_URL", "https://localhost:7143") + path, data=data), timeout=10)
    except urllib.error.HTTPError as error: response = error
    return response.code, response.read().decode("utf-8"), response.headers
for path, expected in [("/",200),("/Account/Login",200),("/Dashboard",302),("/Profile",302),("/Dashboard/Branch/1?role=propietario",302),("/Account/Logout",302)]:
    status, body, headers = request(path)
    assert status == expected, (path,status)
    if path == "/Account/Login":
        assert "__RequestVerificationToken" in body
        assert "/css/variables.css" in body and "/css/site.css" in body
        assert "secure" in str(headers.get("Set-Cookie")).lower()
        assert "frame-ancestors" in headers.get("Content-Security-Policy", "")
    print(path, status)
status, body, _ = request("/Account/Login?returnUrl=https%3A%2F%2Fevil.example")
assert status == 200 and 'value="https://evil.example"' not in body
print("Retorno externo descartado")
status, _, _ = request("/Account/Login", b"Correo=x&Contrasena=x")
assert status == 400
print("POST sin antiforgery: 400")
statuses = [request("/Account/Login", b"Correo=x&Contrasena=x")[0] for _ in range(5)]
assert statuses[-1] == 429
print("Limite de intentos: 429. Pruebas HTTP correctas; ninguna escritura en BD.")
