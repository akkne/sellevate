#!/usr/bin/env python3
"""Check that tenant scope comes from the authenticated JWT via ITenantContext.

The HTTP contract generator additionally verifies the real action parameter
types, including models with names outside the request filename convention.
"""
from pathlib import Path
import re
import sys

from lib_csharp_source import enumerate_source_files, is_skipped, iterate_code_lines

REPOSITORY_ROOT = Path(__file__).resolve().parents[1]
REQUEST_DTO_FILENAME_PATTERN = re.compile(r"(Request|Dto)\.cs$")
ORGANIZATION_ID = re.compile(r"\bOrganizationId\b", re.IGNORECASE)
BINDING = re.compile(r"\[\s*From(?:Query|Route|Header)\b[^]]*]\s*[^,);\n]+", re.MULTILINE)
ROUTE = re.compile(
    r'(?:\[\s*(?:Route|Http(?:Get|Post|Put|Patch|Delete|Head|Options))\b'
    r'|\bMap(?:Get|Post|Put|Patch|Delete|Group|Methods)\b)\s*\(\s*'
    r'"[^"\n]*\{organizationId\b[^}]*}[^"\n]*"', re.IGNORECASE,
)
HEADER = re.compile(r'(?:"X-Organization-Id"|IdentityHeaders\.OrganizationId\b)', re.IGNORECASE)

ADMIN_MODELS = "backend/modules/Identity/Features/PlatformAdmin/Models"
# These bodies select the target of an explicit superadministrator operation.
ALLOWED_REQUEST_DTO_PATHS = {
    f"{ADMIN_MODELS}/{name}RequestDto.cs"
    for name in ("CreateImpersonation", "SetTeamMembership", "BootstrapOrganizationAdmin")
}
# The platform's read-only quota screen may address one organization. PUT has no such parameter.
QUOTA_CONTROLLER = "backend/modules/Ai/Features/Quotas/AdminAiQuotaController.cs"
QUOTA_READ = '[HttpGet("{organizationId:guid}"'
# These files are persistence records or response types, never incoming HTTP parameters.
NON_REQUEST_MODELS = {
    f"{ADMIN_MODELS}/PlatformTeamMemberDto.cs",
    "backend/modules/Learning/Features/Assignments/Models/AssignmentReminderRequest.cs",
    "backend/modules/Organization/Features/DemoRequests/Models/DemoRequest.cs",
    "backend/modules/Organization/Features/DemoRequests/Models/DemoRequestDto.cs",
}


def check_source(relative: str, text: str):
    check_body = (REQUEST_DTO_FILENAME_PATTERN.search(relative)
                  and relative not in ALLOWED_REQUEST_DTO_PATHS | NON_REQUEST_MODELS)
    for line_number, code in iterate_code_lines(text):
        if check_body and ORGANIZATION_ID.search(code):
            yield line_number, "Получайте организацию из ITenantContext, а не поля запроса"

    source = "\n".join("" if line.lstrip().startswith("//") else line for line in text.splitlines())
    for match in BINDING.finditer(source):
        if ORGANIZATION_ID.search(match[0]) or HEADER.search(match[0]):
            yield source.count("\n", 0, match.start()) + 1, "Организацию нельзя привязывать к HTTP-параметру"
    for match in ROUTE.finditer(source):
        if relative != QUOTA_CONTROLLER or match[0] != QUOTA_READ:
            yield source.count("\n", 0, match.start()) + 1, "Маршрут не может выбирать организацию"
    if relative.startswith("backend/modules/"):
        for match in HEADER.finditer(source):
            yield source.count("\n", 0, match.start()) + 1, "Модуль не должен читать заголовок организации"


def lint_file(path: Path):
    absolute = path.resolve()
    relative = absolute.relative_to(REPOSITORY_ROOT) if absolute.is_relative_to(REPOSITORY_ROOT) else absolute
    return list(check_source(relative.as_posix(), path.read_text(encoding="utf-8-sig")))


def main(argv):
    total = 0
    for allowed in sorted(ALLOWED_REQUEST_DTO_PATHS | NON_REQUEST_MODELS | {QUOTA_CONTROLLER}):
        if not (REPOSITORY_ROOT / allowed).is_file():
            print(f"{allowed}: путь в правилах tenancy-boundary-lint устарел")
            total += 1
    for root in argv[1:] or ["backend"]:
        for path in enumerate_source_files(root):
            if is_skipped(path):
                continue
            for line_number, reason in lint_file(path):
                print(f"{path}:{line_number}: {reason}")
                total += 1
    print(f"tenancy-boundary-lint: {total} violation(s) found." if total else "tenancy-boundary-lint: clean.")
    return int(bool(total))


if __name__ == "__main__":
    sys.exit(main(sys.argv))
