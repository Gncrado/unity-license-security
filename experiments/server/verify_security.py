"""
Automated end-to-end verification suite for LicenseServer.Api Phase 1 + Phase 2 security controls.
Starts the real ASP.NET Core server against an isolated temporary SQLite database and verifies:
  1. Security response headers (nosniff, DENY, no-store, CSP, no Server banner)
  2. Active license flow (player1 -> HTTP 200, +1 active GameSession)
  3. Idempotency-Key replay (same sessionId, 0 extra rows)
  4. Single active session enforcement (2nd start closes 1st session)
  5. Unlicensed user denial (player2 -> HTTP 403, 0 sessions, LicenseDenied audit)
  6. JWT revocation via POST /api/auth/logout -> same JWT rejected with HTTP 401
  7. POST /api/game/end explicitly closes active sessions
  8. Account lockout after 5 failed passwords -> 6th attempt even with right password returns HTTP 423
  9. Rate limiting on /api/auth/login -> HTTP 429 Too Many Requests + Retry-After
 10. SecurityEvents audit trail persisted in SQLite
"""

import base64
import json
import os
import secrets
import sqlite3
import subprocess
import sys
import tempfile
import time
import urllib.error
import urllib.request

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
API_DIR = os.path.join(REPO_ROOT, "server", "LicenseServer.Api")
API_CSPROJ = os.path.join(API_DIR, "LicenseServer.Api.csproj")


def resolve_dotnet():
    local_dir = os.path.join(os.environ.get("LOCALAPPDATA", ""), "Microsoft", "dotnet")
    local_exe = os.path.join(local_dir, "dotnet.exe")
    if os.path.exists(local_exe):
        return local_exe, local_dir
    return "dotnet", None


DOTNET_EXE, DOTNET_ROOT_DIR = resolve_dotnet()


def http_request(method, url, body=None, headers=None):
    hdrs = dict(headers or {})
    data = None
    if body is not None:
        data = json.dumps(body).encode("utf-8")
        hdrs.setdefault("Content-Type", "application/json")
    req = urllib.request.Request(url, data=data, headers=hdrs, method=method)
    t0 = time.perf_counter()
    try:
        with urllib.request.urlopen(req, timeout=10) as resp:
            raw = resp.read().decode("utf-8")
            elapsed_ms = (time.perf_counter() - t0) * 1000.0
            return resp.status, dict(resp.headers), json.loads(raw) if raw else None, elapsed_ms
    except urllib.error.HTTPError as err:
        raw = err.read().decode("utf-8")
        elapsed_ms = (time.perf_counter() - t0) * 1000.0
        parsed = None
        if raw:
            try:
                parsed = json.loads(raw)
            except json.JSONDecodeError:
                parsed = raw
        return err.code, dict(err.headers), parsed, elapsed_ms


def wait_for_health(base_url, timeout_s=25):
    deadline = time.time() + timeout_s
    while time.time() < deadline:
        try:
            code, _, _, _ = http_request("GET", f"{base_url}/api/health")
            if code == 200:
                return True
        except Exception:
            pass
        time.sleep(0.25)
    return False


def assert_eq(label, actual, expected):
    if actual != expected:
        raise AssertionError(f"[FAIL] {label}: expected {expected!r}, got {actual!r}")
    print(f"[PASS] {label}: {actual!r}")


def run_server_process(dll_path, env, port):
    proc = subprocess.Popen(
        [DOTNET_EXE, dll_path, "--urls", f"http://127.0.0.1:{port}"],
        cwd=API_DIR,
        env=env,
        stdout=subprocess.PIPE,
        stderr=subprocess.STDOUT,
        text=True,
    )
    if not wait_for_health(f"http://127.0.0.1:{port}"):
        proc.kill()
        out, _ = proc.communicate()
        raise RuntimeError(f"Server failed to start on port {port}:\n{out}")
    return proc


def main():
    build_env = os.environ.copy()
    if DOTNET_ROOT_DIR:
        build_env["DOTNET_ROOT"] = DOTNET_ROOT_DIR
        build_env["PATH"] = DOTNET_ROOT_DIR + os.pathsep + build_env.get("PATH", "")

    print(f"=== Building LicenseServer.Api using {DOTNET_EXE} ===")
    build = subprocess.run(
        [DOTNET_EXE, "build", API_CSPROJ, "-c", "Debug"],
        cwd=REPO_ROOT,
        env=build_env,
        capture_output=True,
        text=True,
    )
    if build.returncode != 0:
        print(build.stdout)
        print(build.stderr)
        sys.exit(1)

    dll_path = os.path.join(API_DIR, "bin", "Debug", "net10.0", "LicenseServer.Api.dll")
    if not os.path.exists(dll_path):
        raise FileNotFoundError(f"Built DLL not found: {dll_path}")

    with tempfile.TemporaryDirectory(prefix="slappybird_sec_test_") as tmpdir:
        db_path = os.path.join(tmpdir, "test_security.db")
        signing_key = base64.b64encode(secrets.token_bytes(32)).decode("ascii")

        base_env = build_env.copy()
        base_env.update({
            "ASPNETCORE_ENVIRONMENT": "Development",
            "ConnectionStrings__DefaultConnection": f"Data Source={db_path};Foreign Keys=True",
            "Jwt__SigningKey": signing_key,
            "Seed__Player1Password": "LicenseDemo1@2026",
            "Seed__Player2Password": "LicenseDemo2@2026",
        })

        # Apply EF Core migrations to temporary DB
        print("=== Applying EF Core migrations to isolated SQLite DB ===")
        mig = subprocess.run(
            [DOTNET_EXE, "ef", "database", "update", "--no-build"],
            cwd=API_DIR,
            env=base_env,
            capture_output=True,
            text=True,
        )
        if mig.returncode != 0:
            print(mig.stdout)
            print(mig.stderr)
            sys.exit(1)

        # Seed demo users
        print("=== Seeding demo users ===")
        seed = subprocess.run(
            [DOTNET_EXE, dll_path, "--SeedDemo=true"],
            cwd=API_DIR,
            env=base_env,
            capture_output=True,
            text=True,
        )
        if seed.returncode != 0:
            print(seed.stdout)
            print(seed.stderr)
            sys.exit(1)
        print(seed.stdout.strip())

        # ---- PART A: Functional, Headers, Idempotency, Single Active Session, Logout Revocation, Lockout ----
        # Raise login rate limit temporarily for Part A so lockout can be exercised before IP rate limit triggers.
        env_a = base_env.copy()
        env_a["Security__LoginRateLimitPermitLimit"] = "30"
        env_a["Security__MaxFailedLoginAttempts"] = "5"
        env_a["Security__LockoutMinutes"] = "5"

        port_a = 17211
        base_a = f"http://127.0.0.1:{port_a}"
        proc_a = run_server_process(dll_path, env_a, port_a)
        try:
            # 1. Security Headers & Server Banner Suppression
            code, hdrs, _, _ = http_request("GET", f"{base_a}/api/health")
            hdrs_lower = {k.lower(): v for k, v in hdrs.items()}
            assert_eq("Health 200", code, 200)
            assert_eq("Header X-Content-Type-Options", hdrs_lower.get("x-content-type-options"), "nosniff")
            assert_eq("Header X-Frame-Options", hdrs_lower.get("x-frame-options"), "DENY")
            assert_eq("Header Cache-Control", hdrs_lower.get("cache-control"), "no-store")
            assert_eq("Header CSP", hdrs_lower.get("content-security-policy"), "default-src 'none'")
            assert_eq("Header X-Request-Id present", bool(hdrs_lower.get("x-request-id")), True)
            assert_eq("Server header suppressed", "server" in hdrs_lower, False)

            # 2. Login player1 (licensed)
            code, _, body, _ = http_request(
                "POST", f"{base_a}/api/auth/login",
                {"username": "player1", "password": "LicenseDemo1@2026"},
            )
            assert_eq("player1 login 200", code, 200)
            token1 = body["token"]
            auth1 = {"Authorization": f"Bearer {token1}"}

            # 3. Start game with Idempotency-Key + replay
            idem_hdrs = {**auth1, "Idempotency-Key": "round-key-001"}
            code1, _, s1, _ = http_request("POST", f"{base_a}/api/game/start", headers=idem_hdrs)
            code2, _, s2, _ = http_request("POST", f"{base_a}/api/game/start", headers=idem_hdrs)
            assert_eq("Game start #1 200", code1, 200)
            assert_eq("Idempotent replay 200", code2, 200)
            assert_eq("Idempotent replay same sessionId", s2["sessionId"], s1["sessionId"])
            assert_eq("Idempotent replay flag", s2.get("idempotentReplay"), True)

            # 4. Second distinct start closes first session (Single Active Session)
            code3, _, s3, _ = http_request("POST", f"{base_a}/api/game/start", headers=auth1)
            assert_eq("Game start #2 200", code3, 200)
            assert_eq("New sessionId generated", s3["sessionId"] != s1["sessionId"], True)

            with sqlite3.connect(db_path) as conn:
                active_rows = conn.execute(
                    "SELECT Id FROM GameSessions WHERE UserId = 1 AND IsActive = 1"
                ).fetchall()
                total_rows = conn.execute(
                    "SELECT COUNT(*) FROM GameSessions WHERE UserId = 1"
                ).fetchone()[0]
            assert_eq("Total sessions for player1 (idempotent didn't duplicate)", total_rows, 2)
            assert_eq("Active sessions for player1 (single active enforced)", len(active_rows), 1)
            assert_eq("Only newest session is active", active_rows[0][0].lower(), s3["sessionId"].lower())

            # 5. Explicit /api/game/end closes active session
            code_end, _, end_body, _ = http_request("POST", f"{base_a}/api/game/end", headers=auth1)
            assert_eq("POST /api/game/end 200", code_end, 200)
            assert_eq("Closed count", end_body["closedCount"], 1)

            # 6. Logout revokes JWT immediately -> same token rejected with 401
            code_lo, _, _, _ = http_request("POST", f"{base_a}/api/auth/logout", headers=auth1)
            assert_eq("POST /api/auth/logout 200", code_lo, 200)

            code_rev_me, _, _, _ = http_request("GET", f"{base_a}/api/auth/me", headers=auth1)
            code_rev_start, _, _, _ = http_request("POST", f"{base_a}/api/game/start", headers=auth1)
            assert_eq("Revoked JWT rejected on /api/auth/me (401)", code_rev_me, 401)
            assert_eq("Revoked JWT rejected on /api/game/start (401)", code_rev_start, 401)

            # 7. Unlicensed player2 denied with 403
            code_p2, _, body_p2, _ = http_request(
                "POST", f"{base_a}/api/auth/login",
                {"username": "player2", "password": "LicenseDemo2@2026"},
            )
            assert_eq("player2 login 200", code_p2, 200)
            code_deny, _, _, _ = http_request(
                "POST", f"{base_a}/api/game/start",
                headers={"Authorization": f"Bearer {body_p2['token']}"},
            )
            assert_eq("player2 /api/game/start denied (403)", code_deny, 403)

            # 8. Unknown username constant-time guard returns 401
            code_unk, _, _, _ = http_request(
                "POST", f"{base_a}/api/auth/login",
                {"username": "does_not_exist", "password": "WrongPassword!"},
            )
            assert_eq("Unknown user returns 401", code_unk, 401)

            # 9. Account Lockout: 5 failed passwords on player2 -> 6th attempt even with RIGHT password returns 423
            for attempt in range(1, 6):
                c_fail, _, _, _ = http_request(
                    "POST", f"{base_a}/api/auth/login",
                    {"username": "player2", "password": f"WrongPass{attempt}!"},
                )
                assert_eq(f"Bad login #{attempt} returns 401", c_fail, 401)

            c_lock, hdrs_lock, body_lock, _ = http_request(
                "POST", f"{base_a}/api/auth/login",
                {"username": "player2", "password": "LicenseDemo2@2026"},
            )
            assert_eq("6th login on locked account returns 423 Locked", c_lock, 423)
            assert_eq("Retry-After header set on 423", "retry-after" in {k.lower() for k in hdrs_lock}, True)
        finally:
            proc_a.terminate()
            proc_a.wait(timeout=5)

        # ---- PART B: IP Rate Limiting on /api/auth/login (Default 5 req/min -> 6th returns 429) ----
        env_b = base_env.copy()
        env_b["Security__LoginRateLimitPermitLimit"] = "5"
        env_b["Security__LoginRateLimitWindowSeconds"] = "60"
        port_b = 17212
        base_b = f"http://127.0.0.1:{port_b}"
        proc_b = run_server_process(dll_path, env_b, port_b)
        try:
            for i in range(1, 6):
                c, _, _, _ = http_request(
                    "POST", f"{base_b}/api/auth/login",
                    {"username": "player1", "password": "LicenseDemo1@2026"},
                )
                assert_eq(f"Rate-limit login #{i} allowed (200)", c, 200)

            c6, hdrs6, _, _ = http_request(
                "POST", f"{base_b}/api/auth/login",
                {"username": "player1", "password": "LicenseDemo1@2026"},
            )
            assert_eq("6th login hits IP Rate Limit (429)", c6, 429)
            assert_eq("Retry-After header set on 429", "retry-after" in {k.lower() for k in hdrs6}, True)
        finally:
            proc_b.terminate()
            proc_b.wait(timeout=5)

        # ---- Verify SecurityEvents Audit Trail in SQLite ----
        with sqlite3.connect(db_path) as conn:
            events = dict(conn.execute(
                "SELECT EventType, COUNT(*) FROM SecurityEvents GROUP BY EventType"
            ).fetchall())
        print("\n=== Persisted SecurityEvents Summary ===")
        for ev, cnt in sorted(events.items()):
            print(f"  {ev}: {cnt}")

        for required in (
            "LoginSuccess", "LoginFailed", "AccountLocked", "RateLimitHit",
            "LicenseDenied", "SessionStarted", "SessionEnded",
            "TokenRevoked", "TokenRejectedRevoked",
        ):
            assert_eq(f"Audit event recorded: {required}", events.get(required, 0) >= 1, True)

    print("\nALL SERVER SECURITY TESTS PASSED (100%)!")


if __name__ == "__main__":
    main()
