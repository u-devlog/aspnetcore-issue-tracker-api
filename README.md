# aspnetcore-issue-tracker-api

업무와 버그, 기능 요청을 한 곳에서 관리하는 ASP.NET Core Controller 기반 REST API입니다.
프런트엔드 없이 Swagger UI에서 가입부터 업무담당자 지정, 검색, 토큰 갱신까지 실습할 수 있습니다.

[실행 방법](#실행) · [Swagger 테스트 순서](#swagger에서-검증하기)

![Swagger UI에서 보는 인증, 이슈 관리, 내 정보 조회 API 예시](docs/images/swagger-ui.png)

## 주요 기능

- JWT 인증 및 Refresh Token 기반 자동 갱신
- 업무요청자·업무담당자·관리자 권한 관리
- 이슈 목록·상세 조회, 검색·필터·마감일 관리
- 대시보드 통계와 칸반 보드 상태 변경
- 댓글, 변경 이력, SignalR 실시간 알림 및 읽음 처리
- 날짜별 개인 체크리스트 및 완료 상태 관리
- 이슈 첨부파일 업로드·다운로드·삭제 (PNG, JPG, PDF, UTF-8 TXT, 파일당 최대 10MB)
- Redis 이슈 목록 캐시와 변경 시 캐시 무효화

프론트엔드는 React와 TanStack Query로 조회 및 변경 데이터를 관리합니다. 화면 예시는 [프론트엔드 README](https://github.com/u-devlog/react-issue-tracker-web#주요-화면)에서 확인할 수 있습니다.

## 이슈 변경 이력과 복구

- `GET /api/v1/issues/{id}/history?page=1&pageSize=20`은 최신순으로 변경자 ID, UTC 시각과 변경 전후 상태를 반환합니다. 페이지 크기는 1~100입니다.
- `DELETE /api/v1/issues/{id}`는 삭제 시각을 기록합니다. 일반 목록, 상세 조회와 수정에서 삭제된 이슈를 제외합니다.
- `POST /api/v1/issues/{id}/restore`로 삭제된 이슈를 복구합니다. `GET /api/v1/issues?deletedOnly=true&sortBy=updatedAt`으로 업무요청자는 자신의 휴지통을, 관리자는 전체 휴지통을 조회합니다.
- 이력 조회와 복구는 업무요청자와 관리자만 가능합니다. 업무담당자에게는 과거 내용이 공개되지 않습니다.
- 이력은 기능 도입 이후부터 기록되며 삭제된 이슈의 내용도 DB에 남습니다.

## 사용자 권한

신규 계정과 역할 컬럼이 없던 기존 계정은 기본적으로 USER입니다.
`GET /api/v1/issues/dashboard?today=2028-02-29`는 조회 가능한 이슈의 상태별 수와 완료율, 기한 초과·마감 임박 목록을 반환합니다. `today` 생략 시 UTC 날짜를 사용합니다. 각 목록은 `overduePage`, `upcomingPage`로 5건씩 조회합니다.

마감일 `dueDate`는 `YYYY-MM-DD` 형식입니다. 이슈 전체 수정 시 null로 보내거나 생략하면 해제됩니다. 목록은 `sortBy=dueDate&sortOrder=asc` 또는 `desc`로 정렬하며 미지정 항목은 항상 마지막에 표시합니다.

### 완료 승인

업무 상태는 대기 → 진행 중 → 검수 대기(`IN_REVIEW`) → 완료 순서로 변경합니다. 담당자 또는 관리자가 검수를 요청하고, 미지정 업무는 요청자도 검수를 요청할 수 있습니다. 업무요청자 또는 관리자는 검수를 승인하거나 사유(최대 500자)를 입력해 진행 중으로 반려합니다. 기존 완료 업무는 유지되며 요청자·관리자는 재개할 수 있습니다.

검수 요청·승인·반려는 `PATCH /api/v1/issues/{id}/status`의 `status`에 목표 상태를 전달하며, 검수 반려 시 `reason`을 함께 보내세요. 최근 반려 사유는 상세 및 변경 이력에 기록되고 관련 사용자에게 실시간 알림을 보냅니다.

### 반복 업무

`/api/v1/recurring-tasks`에서 매일·매주·매월 반복 업무를 등록·수정하고 `PATCH /{id}/active`로 중지·재개합니다. 기본 시간대는 Asia/Seoul이며 `RecurringTasks__TimeZone`으로 설정할 수 있습니다. 작업은 20초마다 오늘까지 예정된 이슈를 생성합니다. 생성일이 곧 마감일이며, 월말보다 긴 반복일은 해당 월의 마지막 날에 실행합니다. 서버 재시작 시 누락된 일정을 작은 배치로 보완하고 중지 기간에는 업무를 생성하지 않습니다. 보관된 프로젝트의 일정은 중지됩니다.

### 프로젝트 관리

`GET/POST /api/v1/projects`로 프로젝트를 조회·등록하고, `PUT /api/v1/projects/{id}`로 수정하며 `PATCH /api/v1/projects/{id}/archive`에 `archived`를 전달해 보관·복구합니다. 생성자 및 관리자가 프로젝트를 관리하고, 연결된 업무를 볼 수 있는 사용자는 프로젝트와 본인 조회 권한 내의 상태별 건수를 확인합니다. 이슈 등록·수정의 `projectId`는 선택 입력이며, 조회에는 `projectId` 필터를 사용할 수 있습니다. 보관된 프로젝트에는 새 업무를 연결할 수 없습니다.

### 업무 캘린더

`GET /api/v1/issues/calendar?from=2028-02-01&to=2028-02-29&page=1`은 조회 가능한 업무를 마감일 기준으로 반환합니다. 시작·종료일은 포함되며 범위는 최대 62일, 페이지당 100건입니다.

### 칸반 보드

각 열은 `GET /api/v1/issues?status=OPEN&sortBy=updatedAt&sortOrder=desc`에서 상태를 `OPEN`, `IN_PROGRESS`, `IN_REVIEW`, `DONE`으로 바꿔 조회합니다. 다른 열로 옮길 때만 `PATCH /api/v1/issues/{id}/status`로 목표 상태를 보냅니다. 기존 권한, 이력 및 알림 정책을 적용하며 열 안의 수동 순서는 저장하지 않습니다.

### 업무별 역할과 사용자 권한

사용자 권한은 일반 사용자(`USER`)와 관리자(`ADMIN`)입니다. 업무요청자(`createdBy`, 응답의 `requester`)와 업무담당자(`assigneeId`, 응답의 `assignee`)는 이슈별로 결정합니다. 두 역할을 겸할 수 있고, 업무담당자는 미지정일 수 있습니다. 겸임하면 각 권한을 모두 갖습니다.

| 작업 | 업무요청자 | 업무담당자 | 관리자 |
| --- | --- | --- | --- |
| 활성 이슈 조회·댓글 작성·상태 변경 | 가능 | 가능 | 가능 |
| 내용·마감일 수정 및 업무담당자 지정 | 가능 | 불가 | 가능 |
| 변경 이력 조회·삭제·복구 | 가능 | 불가 | 가능 |
| 다른 사용자의 시스템 권한 변경 | 불가 | 불가 | 가능 |

관련 없는 일반 사용자는 접근할 수 없습니다. 본인과 관리자에게만 이메일 전체를 표시합니다.

업무요청자·업무담당자·관리자는 활성 이슈에 댓글을 남길 수 있습니다. 댓글 수정과 삭제는 본인만 가능하며 관리자는 다른 댓글도 삭제할 수 있습니다.
ADMIN은 모든 이슈를 조회·수정·삭제하고 다른 사용자의 역할을 변경할 수 있습니다.
자기 역할은 변경할 수 없습니다. 권한은 다음 요청부터 기존 JWT에도 반영됩니다.

최초 관리자는 회원가입 후 `GET /api/v1/users/me`에서 ID를 확인합니다.
DB 운영자가 본인 확인을 마친 계정의 UUID로 아래 값을 교체해 PostgreSQL에서 한 번 실행합니다.

```sql
UPDATE "USERS" SET "ROLE" = 'ADMIN' WHERE "ID" = '<확인한 UUID>' RETURNING "ID", "ROLE";
```

이후 관리자는 `PUT /api/v1/users/{id}/role`에 `{"role":"ADMIN"}` 또는 `{"role":"USER"}`를 보냅니다.
현재 역할은 `GET /api/v1/users/me`의 `data.role`에서 확인합니다.

## Redis 이슈 목록 캐시

Compose는 Redis 7을 내부 네트워크에서만 실행합니다. API를 별도로 실행하는 경우
`ConnectionStrings__Redis`에 전용 Redis 주소를 설정하세요. 설정하지 않으면 PostgreSQL만 사용합니다.
테스트용 주소는 `STARTER_TEST_REDIS`로 분리합니다.

- 일반 이슈 목록만 60초간 캐시합니다. 휴지통·상세·이력은 DB에서 조회합니다.
- 키는 DB 변경 버전, 사용자 ID, 정렬·필터·페이지를 포함한 조회 조건의 SHA-256 해시로 구성합니다.
- 매 요청에서 PostgreSQL의 `issue_cache_revision`을 한 번 읽습니다. 이슈 쓰기, 사용자 역할·이름·이메일 변경과 사용자 삭제 시 트리거가 같은 트랜잭션에서 버전을 교체합니다. 이전 키는 만료되거나 용량 제한으로 제거됩니다.
- Redis가 연결되지 않거나 읽기·쓰기 시간이 초과되면 DB 결과를 사용합니다. Redis 장애 중에도 DB 버전은 바뀝니다.
- Redis는 디스크 저장을 끄고 64MB에서 LRU로 키를 제거합니다. DB 초기화 계정은 테이블, 함수와 트리거를 만들 수 있어야 합니다.

### 로컬 성능 비교

| 항목 | 적용 전 | Redis 적용 |
| --- | ---: | ---: |
| p95 응답 시간 (3회 중앙값) | 9.96 ms | 6.45 ms |
| 300회당 DB SELECT | 1,200 | 304 |
| 캐시 적중 | 해당 없음 | 299/300 (99.7%) |

Docker의 .NET 10 Release, PostgreSQL 17, Redis 7에서 측정했습니다.
기존 main(d62c60f)과 변경 API를 같은 임시 DB에 연결하고, 업무요청자 자신이 담당하는 이슈 1,000건을 준비했습니다.
동일 사용자로 `GET /api/v1/issues?page=1&pageSize=10`을 50회 예열하고 버전을 교체한 뒤
한 번에 한 요청씩 300회 실행했습니다. 각 회차의 p95는 HTTP 요청부터 JSON 파싱까지 측정한 285번째 순위 값입니다.
적용 전 10.38/9.96/8.84 ms, 적용 후 6.87/6.45/4.63 ms였습니다.
SELECT 수는 테스트 DB의 pg_stat_statements, 적중 수는 전용 Redis의 INFO stats 증분으로 확인했습니다.

같은 페이지를 반복하는 읽기 중심 시나리오입니다. 최초 미스는 버전 조회가 추가되어 SELECT 5회가 필요합니다.
모든 이슈 쓰기가 한 버전 행을 갱신하므로 변경이 잦으면 적중률이 낮아지고 쓰기 경합이 생길 수 있습니다.

## 실시간 알림

`/api/v1/hubs/notifications`에 JWT로 연결합니다. 업무 배정·상태 변경·댓글 작성·알림 읽음 처리의 DB 저장이 완료되면 대상 사용자에게 `NotificationsChanged` 이벤트를 보냅니다. 프론트는 기존 알림 API를 다시 호출하며, 연결 실패 시 30초 주기 조회로 누락된 알림을 확인합니다.

## 첨부파일

Docker Compose는 업로드 파일을 `attachments` 볼륨에 저장합니다. API를 별도로 실행할 때 `Attachments__Directory`로 저장 경로를 지정할 수 있습니다. 데이터 백업에는 PostgreSQL과 첨부파일 볼륨을 함께 포함하세요. 운영 환경에서는 악성 파일 검사를 추가해야 합니다.

## 데이터베이스 스키마

[database/schema.sql](database/schema.sql)은 PostgreSQL 17 기준으로 테이블 10개, 기본키, 외래키, 인덱스 및 Redis 캐시 갱신 트리거를 생성합니다.

- **자동 초기화** — 빈 DB에 API가 처음 연결하면 EF Core `EnsureCreatedAsync`와 시작 SQL로 스키마를 구성합니다.
- **직접 초기화** — API를 실행하기 전에 빈 DB에 `database/schema.sql`을 한 번 실행할 수 있습니다. 스크립트에는 실제 사용자 정보, 업무 데이터 및 연결 정보가 포함되지 않습니다.
- **기존 DB** — API 시작 시 [DatabaseExtensions.cs](src/Starter.Api/Extensions/DatabaseExtensions.cs)의 SQL이 스키마를 갱신합니다. DB 계정에 스키마 변경 권한이 필요합니다.

## 실행

Docker Compose가 포함된 Docker Desktop을 실행한 뒤 저장소 루트에서 진행합니다.

```powershell
# 최초 1회만 실행합니다. .env에 서로 다른 무작위 키 두 개를 생성합니다.
./init.ps1
docker compose up -d --build
```

Linux 또는 macOS에서는 init.ps1 대신 아래 명령을 사용합니다.

```sh
(umask 077; set -C; printf 'DB_PASSWORD=%s\nJWT_KEY=%s\n' "$(openssl rand -base64 32)" "$(openssl rand -base64 32)" > .env)
```

[Swagger UI](http://localhost:5080/swagger/index.html) · [OpenAPI JSON](http://localhost:5080/swagger/v1/swagger.json)

API는 로컬 루프백에만 바인딩합니다. 포트를 변경하려면 .env에 API_PORT를 지정합니다.
`docker compose down`으로 중지해도 PostgreSQL 볼륨은 유지됩니다. 기존 볼륨을 사용하는 동안 DB_PASSWORD를 유지하세요.

## Swagger에서 검증하기

1. POST /api/v1/auth/register → Try it out → 아래 JSON을 넣고 Execute를 누릅니다. 성공하면 201과 사용자 ID가 반환됩니다.
2. POST /api/v1/auth/login에 같은 email과 password만 보내세요.
3. 응답의 data.accessToken 값만 Authorize에 입력합니다. Swagger가 Bearer 접두사를 추가합니다.
4. GET /api/v1/users/me에서 내 ID와 이름을 확인합니다.
5. POST /api/v1/issues에 두 번째 JSON을 보내고 data.id를 복사합니다. 업무담당자를 지정하려면 assigneeId에 가입한 사용자의 ID를 넣습니다.
6. GET /api/v1/issues/{id}로 조회합니다. PUT에는 전체 본문을 넣고 status를 IN_PROGRESS로 변경합니다. DELETE 후 다시 조회하면 404입니다.

**회원가입 예시** (테스트 전용)

```json
{"email":"dev@example.com","password":"Example123!","name":"민지"}
```

**이슈 등록 예시**

```json
{
  "title": "Login 오류",
  "description": "로그인 후 목록 화면이 열리지 않음",
  "type": "BUG",
  "status": "OPEN",
  "priority": "HIGH",
  "assigneeId": null
}
```

| 필드 | 허용 값 |
| --- | --- |
| type | TASK, BUG, FEATURE |
| status | OPEN, IN_PROGRESS, DONE |
| priority | LOW, MEDIUM, HIGH |
| sortBy | createdAt (기본), updatedAt, title, priority |
| sortOrder | desc (기본), asc |

```http
GET /api/v1/issues?page=1&pageSize=20&keyword=login&status=OPEN&priority=HIGH&type=BUG&sortBy=createdAt&sortOrder=desc
```

업무요청자와 관리자는 조회·수정·삭제할 수 있고 업무담당자는 조회와 상태 변경(PATCH /api/v1/issues/{id}/status)이 가능합니다.
업무요청자·업무담당자·관리자는 활성 이슈에 댓글을 남길 수 있습니다. 댓글 수정과 삭제는 본인만 가능하며 관리자는 다른 댓글도 삭제할 수 있습니다. 권한이 없는 개별 이슈는 404로 처리합니다.
제목과 설명에서 대소문자를 구분하지 않고 검색합니다. page는 1부터, pageSize는 1~100이며 기본 크기는 20입니다.
목록은 data.total, pageNumber, pageSize, items를 반환합니다. 같은 정렬 값은 ID로 순서를 결정합니다.

## 인증과 응답

- [JWT 인증 설정](src/Starter.Api/Extensions/AuthenticationExtensions.cs)에서 JWT 서명, 발급자, 대상, 만료를 확인한 뒤 sub를 사용자 ID로 사용합니다.
- [인증 서비스](src/Starter.Api/Services/AuthService.cs)는 이메일을 정규화하고 비밀번호 길이를 10~128자로 제한합니다. 비밀번호는 Identity PasswordHasher로 해시한 값만 저장합니다.
- 로그인 시 HS256 액세스 토큰(15분)과 32바이트 난수 갱신 토큰(7일)을 발급합니다. USERS에는 갱신 토큰의 SHA-256 해시와 만료 시각만 보관합니다.
- POST /api/v1/auth/refresh에 `{"refreshToken":"로그인에서 받은 값"}`을 보냅니다. 성공 시 두 토큰을 모두 교체합니다. 동일 토큰을 재사용하면 401입니다. 새 accessToken으로 다시 Authorize하세요.
- POST /api/v1/auth/logout에 같은 형식으로 최신 갱신 토큰을 보내면 갱신이 차단됩니다. 계정당 한 세션만 갱신할 수 있습니다. 재로그인과 로그아웃 후에도 기존 JWT는 만료까지 유효합니다.
- 성공 응답은 `{"success":true,"data":...}`, 오류는 `{"success":false,"error":"...","traceId":"..."}`입니다. 입력 오류 400, 인증 실패 401, 미존재 404, 이메일 중복 409를 사용합니다.

## 구조

.NET 10 Web API 프로젝트와 테스트 프로젝트를 분리했습니다. 업무 규칙은 서비스에서 처리하고 EF Core의 AppDbContext를 직접 사용합니다.

```mermaid
flowchart LR
    Client[Swagger / Client] --> Middleware[Serilog · 예외 처리 · JWT]
    Middleware --> Controller
    Controller -->|Request DTO| Service
    Service --> Validator[FluentValidation]
    Service --> AppDbContext --> PostgreSQL
    Service -->|Response DTO| Controller
    Controller -->|ApiResponse| Client
```

| 경로 | 역할 |
| --- | --- |
| [Program.cs](src/Starter.Api/Program.cs), [Extensions](src/Starter.Api/Extensions) | 앱 시작, DI, DB 연결, JWT 검증 및 Swagger 설정 |
| [Controllers](src/Starter.Api/Controllers) | 인증, 내 정보, 이슈 HTTP 요청 처리 |
| [DTOs](src/Starter.Api/DTOs), [Validators](src/Starter.Api/Validators) | 요청·응답 모델, 입력 검증 |
| [Services](src/Starter.Api/Services) | 사용자 권한, 토큰 교체, 검색·정렬 및 CRUD |
| [Data](src/Starter.Api/Data), [Entities](src/Starter.Api/Entities), [Enums](src/Starter.Api/Enums) | PostgreSQL 17 테이블 매핑과 데이터 모델 |
| [Middlewares](src/Starter.Api/Middlewares), [Common](src/Starter.Api/Common) | 예외 처리, 공통 응답, 페이징 및 설정 |
| [Tests](tests/Starter.Api.Tests) | xUnit 단위 테스트와 PostgreSQL 통합 테스트 |

### 기능 추가 예시

이슈 검색 조건을 추가할 때는 [IssueQueryRequest](src/Starter.Api/DTOs/Issues/IssueQueryRequest.cs)에 필드를 정의하고
[Validator](src/Starter.Api/Validators/IssueQueryRequestValidator.cs)에 허용 범위를 작성합니다.
[IssueService](src/Starter.Api/Services/IssueService.cs)의 사용자별 조회 범위 안에서 필터를 적용하고
[통합 테스트](tests/Starter.Api.Tests/Integration/IssueApiTests.cs)에서 다른 사용자의 이슈가 섞이지 않는지 확인합니다.

## 테스트와 CI

.NET 10 SDK와 Docker가 있는 환경에서 `dotnet test`를 실행합니다. [ApiFactory](tests/Starter.Api.Tests/Fixtures/ApiFactory.cs)가 테스트 실행 중 DB를 공유하며, 각 시나리오는 고유한 계정을 생성합니다. 기본 통합 테스트는 Testcontainers로 PostgreSQL을 시작하고 종료합니다.
별도 테스트 전용 PostgreSQL을 사용하는 경우에만 STARTER_TEST_DB에 연결 문자열을 지정합니다. 테스트는 데이터를 생성하므로 운영 DB를 사용하지 마세요.
[GitHub Actions](.github/workflows/ci.yml)는 push와 PR마다 Release 빌드, 테스트, Docker 이미지 빌드를 수행합니다.

## 운영 전 고려사항

현재 DB 초기화 및 업데이트 절차는 위의 [데이터베이스 스키마](#데이터베이스-스키마) 절을 참고하세요.
운영 배포 전에는 EF 마이그레이션, HTTPS, 비밀 관리, 로그인 요청 제한을 구성하세요. Swagger는 Development에서만 활성화됩니다.
.env와 실제 토큰을 Git에 올리지 마세요.

## GitHub Actions

main 대상 PR과 main 푸시에서 .NET 빌드, PostgreSQL 통합 테스트, Docker Compose API 응답을 검증합니다. Actions 실행 요약에서 단계별 결과와 줄 커버리지를 확인할 수 있습니다. test-results 아티팩트에 TRX와 Cobertura XML을 14일간 보관합니다.

## 업무담당자 검색

로그인 후 POST /api/v1/users/assignees/search에 {"keyword":"검색어"}를 보냅니다. 이름은 부분 검색, 이메일은 전체 일치로 검색합니다. 관리자는 이메일 일부로도 검색할 수 있습니다. 2~254자를 입력하면 최대 10명을 반환하고 본인과 관리자 외에는 이메일을 일부 가립니다.
GET /api/v1/issues?assignedToMe=true는 현재 사용자가 담당하는 이슈만 반환합니다.
