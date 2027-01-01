"""Public HTTP, real storage, and the same release binary used for DDL and requests."""
from concurrent.futures import ThreadPoolExecutor
from contextlib import contextmanager
from http.client import HTTPConnection
from http.cookies import SimpleCookie
import json
from pathlib import Path
import secrets
import tempfile
from threading import Barrier
import unittest
from uuid import UUID, uuid4

from stand import Stand


def credentials(name):
    return {"email": f"{name}@example.test", "password": secrets.token_hex(18)}


class MonolithSystemTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        temp = tempfile.TemporaryDirectory()
        cls.addClassCleanup(temp.cleanup)
        cls.stand = Stand(Path(temp.name))
        cls.addClassCleanup(cls.stand.compose, "down", "--volumes")
        cls.stand.start()

    @contextmanager
    def api(self, workers=False):
        with self.stand.server(workers) as self.port:
            ready = self.request("GET", "/readyz")
            self.assertEqual({check["name"] for check in ready["checks"]},
                             {"postgres", "redis", "analytics-redis", "mongo"})
            yield

    def request(self, method, path, token=None, body=None, status=200, *, with_headers=False, **headers):
        if token:
            headers["Authorization"] = "Bearer " + token
        if body is not None:
            headers["Content-Type"] = "application/json"
            body = json.dumps(body)
        client = HTTPConnection("127.0.0.1", self.port, timeout=30)
        try:
            client.request(method, path, body=body, headers=headers)
            response = client.getresponse()
            self.assertEqual(response.status, status, f"{method} {path}")
            content = response.read()
            if content and response.headers.get_content_type() == "application/json":
                content = json.loads(content)
            return (content, response.headers) if with_headers else content
        finally:
            client.close()

    def register(self, account, status=200, *, with_headers=False):
        return self.request("POST", "/auth/register", body=dict(account, displayName="Ученик"),
                            status=status, with_headers=with_headers)

    def platform_admin(self):
        owner = {"email": self.stand.env["SUPERADMIN_EMAIL"], "password": self.stand.env["SUPERADMIN_PASSWORD"]}
        return self.request("POST", "/auth/login", body=owner)["accessToken"]

    def team_member(self, admin, org, name, role):
        account = credentials(name)
        user = self.register(account)["userId"]
        self.request("PUT", f"/admin/platform/users/{user}/team", admin,
                     {"organizationId": org, "role": role}, 204)
        token = self.request("POST", "/auth/login", body=account)["accessToken"]
        member = self.request("GET", "/auth/me", token)
        self.assertEqual((member["orgId"], member["orgRole"]), (org, role))
        return user, token

    def counts(self, tables):
        sql = "SELECT " + ", ".join(f"(SELECT count(*) FROM {table})" for table in tables)
        return [int(value) for value in self.stand.sql(sql).split("|")]

    @contextmanager
    def deny_insert(self, table):
        try:
            self.stand.sql(f"REVOKE INSERT ON {table} FROM sellevate_api")
            self.request("GET", "/readyz", status=503)
            yield
        finally:
            self.stand.sql(f"GRANT INSERT ON {table} TO sellevate_api")
        self.request("GET", "/readyz")

    def test_registration_is_atomic_when_one_projection_fails(self):
        tables = ['identity."Users"', 'identity."RefreshTokens"']
        tables += [f'{name}."UserReplicas"' for name in ("learning", "ai", "social", "gamification")]
        with self.api():
            account = credentials("rollback")
            before = self.counts(tables)
            with self.deny_insert('social."UserReplicas"'):
                self.register(account, status=500)
                self.assertEqual(self.counts(tables), before)
            self.register(account)
            self.register(account, status=409)
            self.assertEqual(self.counts(tables), [value + 1 for value in before])

    def test_tenant_profile_and_companies_use_signed_membership(self):
        with self.api():
            admin = self.platform_admin()
            members = []
            for name in ("north", "south"):
                org = self.request("POST", "/organizations", admin, {"name": name, "slug": name}, 201)["id"]
                user, token = self.team_member(admin, org, name, "TenancyAdmin")
                self.request("PUT", "/organizations/profile", token,
                             {"product": name, "icp": "Производство", "scriptStages": ["Разговор"],
                              "tone": "Деловой", "glossary": {}, "bannedClaims": []})
                members.append((user, org, token))

            (user, org, north), (_, _, south) = members
            for schema in ("learning", "ai"):
                self.assertEqual(self.stand.sql(f'SELECT count(*) FROM {schema}."OrganizationProfileReplicas"'), "2")
            company = self.request("POST", "/companies", north, {"name": "Север"}, 201)
            path = "/companies/" + company["id"]
            self.assertEqual(self.request("GET", path, north)["name"], "Север")
            forged = {"X-User-Id": user, "X-Organization-Id": org, "X-User-Role": "SuperAdmin"}
            self.request("GET", path, status=401, **forged)
            self.request("GET", path, south, status=404, **forged)
            self.request("GET", "/organizations", south, status=403, **forged)
            self.assertEqual(self.request("GET", "/organizations/profile", south, **forged)["product"], "south")

    def test_parallel_demo_provisioning_issues_one_invite_per_organization(self):
        with self.api():
            owner = self.platform_admin()
            account = credentials("sales-staff")
            user = self.register(account)["userId"]
            self.request("PUT", f"/admin/users/{user}/role", owner, {"role": "Admin"})
            staff = self.request("POST", "/auth/login", body=account)["accessToken"]
            leads = {}
            for name in ("demo-east", "demo-west"):
                email = f"{name}@example.test"
                accepted = self.request("POST", "/demo-requests", body={
                    "companyName": name, "workEmail": email, "fullName": "Анна Тестовая",
                    "phone": "+7 000 000-00-00", "salesTeamSize": "SixToTwenty", "consentGiven": True,
                }, status=202)
                leads[accepted["id"]] = (name, email)
            self.assertEqual(len(leads), 2)

            tables = ['organization."Organizations"', 'identity."OrganizationReplicas"', 'identity."Invites"']
            before = self.counts(tables)
            routes = [f"/admin/demo-requests/{lead}/provision" for lead in leads]
            self.request("POST", routes[0], staff, {}, 403)
            visible = self.request("GET", "/admin/demo-requests", staff)
            self.assertEqual({row["id"]: row["provisioningState"] for row in visible if row["id"] in leads},
                             dict.fromkeys(leads, "NotProvisioned"))
            self.assertEqual(self.counts(tables), before)

            # Race both leads and a double click on each, using a separate HTTP connection per call.
            start = Barrier(2 * len(routes), timeout=15)

            def provision(route):
                start.wait()
                return self.request("POST", route, owner, {})

            with ThreadPoolExecutor(max_workers=start.parties) as pool:
                results = list(pool.map(provision, routes * 2))
            self.assertEqual(self.counts(tables), [count + 2 for count in before])
            for index, lead in enumerate(leads):
                name, email = leads[lead]
                pair = results[index::len(routes)]
                first, replay = sorted(pair, key=lambda item: item["alreadyProvisioned"])
                self.assertEqual(first["demoRequestId"], lead)
                self.assertFalse(first["alreadyProvisioned"])
                self.assertIsNotNone(first["inviteExpiresAt"])
                self.assertEqual(replay, dict(first, alreadyProvisioned=True, inviteExpiresAt=None))
                self.assertEqual((first["status"], first["provisioningState"]), ("Approved", "AdminInvited"))
                self.assertEqual((first["organization"]["name"], first["inviteEmail"]), (name, email))
                # The default invitation is for TenancySuperAdmin (OrgRole 2).
                stored = self.stand.sql(f"""
                    SELECT o."Id", o."Name", o."Slug", i."Id", i."Email"
                    FROM organization."DemoRequests" d
                    JOIN organization."Organizations" o ON o."Id" = d."OrganizationId"
                    JOIN identity."OrganizationReplicas" r ON r."OrganizationId" = o."Id"
                      AND r."Name" = o."Name" AND r."Slug" = o."Slug"
                    JOIN identity."Invites" i ON i."Id" = d."BootstrapInviteId" AND i."OrganizationId" = o."Id"
                    WHERE d."Id" = '{UUID(lead)}' AND d."ProvisioningState" = 'AdminInvited'
                      AND d."Status" = 'Approved' AND d."ProvisionedAt" IS NOT NULL AND i."Role" = 2
                      AND i."RevokedAt" IS NULL AND i."AcceptedAt" IS NULL AND i."ExpiresAt" > now()
                """)
                org = first["organization"]
                self.assertEqual(stored.split("|"), [org["id"], name, org["slug"], first["inviteId"], email])

            # The extra session holding the provisioning lock must close when the operation finishes.
            sessions = self.stand.sql("SELECT count(*) FROM pg_stat_activity WHERE usename = 'sellevate_api'")
            self.assertEqual(sessions, "1")

    def test_manual_assignment_reminder_survives_retry(self):
        with self.api():
            admin = self.platform_admin()
            org = self.request("POST", "/organizations", admin, {"name": "Отдел", "slug": "sales"}, 201)["id"]
            actor, leader = self.team_member(admin, org, "leader", "TenancyAdmin")
            recipient, employee = self.team_member(admin, org, "employee", "Manager")
            draft = self.request("POST", "/admin/assignments", leader, {
                "title": "Первый звонок", "sourceType": "manual",
                "audience": {"kind": "users", "userIds": [recipient]},
                "content": [{"kind": "dialog_scenario", "reference": "cold-call", "orderIndex": 0}],
                "completionRule": {"kind": "dialog_score", "minimumScore": 80, "requiredCount": 1},
            })
            assignment = draft["id"]
            path = f"/admin/assignments/{assignment}"
            self.assertEqual(self.request("POST", path + "/activate", leader)["status"], "active")
            progress = self.request("GET", path + "/progress", leader)
            self.assertEqual([(row["userId"], row["status"]) for row in progress], [(recipient, "not_started")])

            remind = path + "/remind"
            request_id = uuid4()
            headers = {"Idempotency-Key": str(request_id)}
            for invalid in ("", "invalid", str(UUID(int=0)), f"{request_id}, {uuid4()}"):
                with self.subTest(key=invalid):
                    self.request("POST", remind, leader, status=400, **{"Idempotency-Key": invalid})
            # HTTP field names are case-insensitive. Send two separate header lines via http.client.
            self.request("POST", remind, leader, status=400, **headers, **{"idempotency-key": str(uuid4())})
            self.request("POST", remind, employee, status=403, **headers)
            requests = f"""
                SELECT "RequestId", "AssignmentId", "RequestedBy", "Scope",
                       array_to_string("RecipientIds", ','), "ProcessedAt"
                FROM learning."AssignmentReminderRequests" WHERE "OrganizationId" = '{UUID(org)}'
            """
            self.assertEqual(self.stand.sql(requests), "")
            inbox = self.request("GET", "/notifications", employee)
            issued = [row["relatedEntityId"] for row in inbox if row["notificationType"] == "AssignmentIssued"]
            self.assertEqual(issued, [assignment])
            self.assertNotIn("AssignmentReminder", [row["notificationType"] for row in inbox])

            result = self.request("POST", remind, leader, **headers)
            self.assertEqual(result, {"notifiedCount": 1, "scope": "unfinished"})
            stored = self.stand.sql(requests)
            details, _, processed = stored.rpartition("|")
            self.assertEqual(details, f"{request_id}|{assignment}|{actor}|unfinished|{recipient}")
            self.assertTrue(processed)
            inbox = self.request("GET", "/notifications", employee)
            reminders = [row for row in inbox if row["notificationType"] == "AssignmentReminder"]
            self.assertEqual([row["actionUrl"] for row in reminders], [f"/tree?assignment={assignment}"])

        with self.api():
            self.assertEqual(self.request("POST", remind, leader, **headers), result)
            self.request("POST", remind + "?scope=not_started", leader, status=409, **headers)
            self.assertEqual(self.stand.sql(requests), stored)
            retried = self.request("GET", "/notifications", employee)
            self.assertEqual([row for row in retried if row["notificationType"] == "AssignmentReminder"], reminders)

            key = f"org:{UUID(org).hex}:notifications:inbox:{UUID(recipient).hex}"
            entries = self.stand.compose("exec", "-T", "redis", "redis-cli", "--raw", "LRANGE", key, "0", "-1")
            records = [json.loads(entry) for entry in entries.splitlines()]
            self.assertEqual([row["id"] for row in records if row.get("deliveryKey") == request_id.hex],
                             [reminders[0]["id"]])

    def test_chat_inbox_and_presence_survive_process_restart(self):
        with self.api():
            alice = self.register(credentials("alice"))
            bob = self.register(credentials("bob"))
            sender, receiver = alice["accessToken"], bob["accessToken"]
            request = self.request("POST", "/friends/requests", sender, {"addresseeId": bob["userId"]}, 201)
            self.request("PUT", f'/friends/requests/{request["friendshipId"]}/accept', receiver, status=204)
            chat = self.request("POST", "/chat/conversations", sender, {"friendUserId": bob["userId"]})
            path = f'/chat/conversations/{chat["conversationId"]}/messages'
            message = self.request("POST", path, sender, {"content": "Проверка сохранности"})
            self.request("POST", "/tracking/presence/ping", receiver, status=204)

        with self.api(workers=True):
            messages = self.request("GET", path, receiver)
            self.assertEqual([row["id"] for row in messages], [message["id"]])
            self.assertEqual(messages[0]["content"], "Проверка сохранности")
            inbox = self.request("GET", "/notifications", receiver)
            chats = [row["relatedEntityId"] for row in inbox if row["notificationType"] == "ChatMessageReceived"]
            self.assertEqual(chats, [chat["conversationId"]])
            key = "org:" + bob["userId"].replace("-", "") + ":presence:online"
            for store, expected in (("analytics-redis", bob["userId"]), ("redis", "")):
                self.assertEqual(self.stand.compose("exec", "-T", store, "redis-cli", "--raw",
                                                    "ZRANGE", key, "0", "-1"), expected)
            schedules = self.stand.sql("""SELECT value FROM hangfire."set" WHERE key='recurring-jobs'""")
            self.assertCountEqual(schedules.splitlines(), ["daily-streak-reset", "weekly-league-closure"])

    def test_course_xp_avatar_and_refresh_cookie(self):
        self.assertEqual(self.stand.sql('SELECT "SeedState" FROM learning."__MonolithActivation"'), "complete")
        self.assertEqual(self.stand.sql('SELECT count(*) FROM identity."DefaultAvatars"'), "7")
        # Empty lessons are intentionally hidden from learners. Supply known, offline exercises.
        fixtures = self.stand.sql("""
            INSERT INTO learning."Exercises"
                ("Id","LessonId","Type","OrderInLesson","SerializedContent","CreatedAt","UpdatedAt")
            SELECT gen_random_uuid(), "Id", 'choose_option', 1,
                '{"question":"Ответ","options":[{"text":"Да","is_correct":true},{"text":"Нет","is_correct":false}]}',
                now(), now() FROM learning."Lessons" WHERE "CoursePosition" IS NOT NULL RETURNING "LessonId", "Id"
        """).splitlines()
        self.assertEqual(len(fixtures), 20)
        answers = dict(line.split("|") for line in fixtures)
        with self.api():
            user, headers = self.register(credentials("student"), with_headers=True)
            cookie = SimpleCookie(headers["Set-Cookie"])["refreshToken"]
            self.assertTrue(cookie["secure"] and cookie["httponly"])
            self.assertEqual(cookie["samesite"].lower(), "strict")
            self.assertNotIn("refreshToken", user.keys())
            token = user["accessToken"]
            avatar = self.request("GET", "/avatars/" + user["userId"])
            self.assertTrue(avatar.startswith(b"\x89PNG\r\n\x1a\n"))
            lessons = self.request("GET", "/lessons", token)
            self.assertCountEqual([entry["lessonId"] for entry in lessons], answers.keys())
            lesson = lessons[0]["lessonId"]
            exercise = answers[lesson]
            exercises = self.request("GET", f"/lessons/{lesson}/exercises", token)
            self.assertIn(exercise, [row["exerciseId"] for row in exercises])
            self.assertNotIn("is_correct", json.dumps(exercises))
            self.assertEqual(self.request("GET", "/gamification/progress", token)["totalXpAmount"], 0)
            path = f"/exercises/{exercise}/submit"
            body = {"answer": {"selectedOptionIndex": 0}}
            tables = ['learning."UserExerciseAttempts"', 'learning."UserLessonProgressRecords"',
                      'gamification."CompletedActivities"', 'gamification."UserXpRecords"']
            before = self.counts(tables)
            with self.deny_insert('gamification."UserXpRecords"'):
                self.request("POST", path, token, body, 500)
                self.assertEqual(self.counts(tables), before)
            result = self.request("POST", path, token, body)
            self.assertTrue(result["isCorrect"])
            self.assertEqual(self.counts(tables)[0], before[0] + 1)
        with self.api():
            previous = "refreshToken=" + cookie.value
            renewed = self.request("POST", "/auth/refresh", Cookie=previous)
            self.assertEqual(renewed["userId"], user["userId"])
            progress = self.request("GET", "/gamification/progress", renewed["accessToken"])
            self.assertEqual(progress["totalXpAmount"], 10)
            self.request("POST", "/auth/refresh", Cookie=previous, status=401)
