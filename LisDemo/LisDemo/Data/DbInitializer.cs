using Dapper;
using Microsoft.Data.Sqlite;

namespace LisDemo.Data
{
    public class DbInitializer(string connStr)
    {        
        public async Task CreateTable()
        {
            using var conn = new SqliteConnection(connStr);
            await conn.OpenAsync();

            await conn.ExecuteAsync("""
                CREATE TABLE IF NOT EXISTS DEPARTMENT (
                    DEPT_CODE   TEXT PRIMARY KEY,
                    DEPT_NAME   TEXT NOT NULL,
                    IS_USED     INTEGER NOT NULL DEFAULT 1
                );

                CREATE TABLE IF NOT EXISTS ROLE (
                    ROLE_CODE   TEXT PRIMARY KEY,           -- RECEPTION, TECH, APPROVER, ADMIN
                    ROLE_NAME   TEXT NOT NULL
                );

                CREATE TABLE IF NOT EXISTS EMPLOYEE (
                    EMP_ID              TEXT PRIMARY KEY,
                    NAME_ENC            TEXT NOT NULL,      -- AES (IV 포함 Base64)
                    EMAIL_ENC           TEXT NOT NULL,
                    DEPT_CODE           TEXT NOT NULL REFERENCES DEPARTMENT(DEPT_CODE),
                    ROLE_CODE           TEXT NOT NULL REFERENCES ROLE(ROLE_CODE),
                    EMP_STATUS          TEXT NOT NULL,      -- ACTIVE, LEAVE, RETIRED
                    IS_USED             INTEGER NOT NULL DEFAULT 1,
                    PWD_HASH            TEXT NOT NULL,
                    PWD_SALT            TEXT NOT NULL,
                    PWD_CHANGED_AT      TEXT NOT NULL,      -- 만료 = 이 값 + 90일
                    MUST_CHANGE_PWD     INTEGER NOT NULL DEFAULT 1,
                    TEMP_PWD_EXPIRES_AT TEXT,               -- 임시 비밀번호일 때만
                    FAIL_COUNT          INTEGER NOT NULL DEFAULT 0,
                    LOCKED_AT           TEXT,               -- NULL이면 잠기지 않음
                    CREATED_BY TEXT, CREATED_AT TEXT, UPDATED_BY TEXT, UPDATED_AT TEXT
                );

                CREATE TABLE IF NOT EXISTS MENU (
                    MENU_ID     TEXT PRIMARY KEY,
                    MENU_NAME   TEXT NOT NULL,
                    PARENT_ID   TEXT REFERENCES MENU(MENU_ID),   -- NULL이면 최상위
                    SORT_ORDER  INTEGER NOT NULL,
                    SCREEN_KEY  TEXT,                            -- NULL이면 폴더(상위 메뉴)
                    IS_USED     INTEGER NOT NULL DEFAULT 1
                );

                CREATE TABLE IF NOT EXISTS ROLE_MENU (
                    ROLE_CODE   TEXT NOT NULL REFERENCES ROLE(ROLE_CODE),
                    MENU_ID     TEXT NOT NULL REFERENCES MENU(MENU_ID),
                    CAN_READ    INTEGER NOT NULL DEFAULT 0,
                    CAN_CREATE  INTEGER NOT NULL DEFAULT 0,
                    CAN_UPDATE  INTEGER NOT NULL DEFAULT 0,
                    CAN_DELETE  INTEGER NOT NULL DEFAULT 0,
                    PRIMARY KEY (ROLE_CODE, MENU_ID)
                );

                CREATE TABLE IF NOT EXISTS LOGIN_HISTORY (
                    HIST_ID     INTEGER PRIMARY KEY AUTOINCREMENT,
                    INPUT_ID    TEXT NOT NULL,              -- 없는 아이디도 기록하려고 FK 아님
                    EVENT       TEXT NOT NULL,              -- LoginEvent
                    RESULT      TEXT NOT NULL,              -- SUCCESS / FAIL
                    FAIL_REASON TEXT,
                    ACTOR_ID    TEXT,                       -- 관리자가 처리했을 때
                    CLIENT_IP   TEXT,
                    PC_NAME     TEXT,
                    CREATED_AT  TEXT NOT NULL
                );

                CREATE TABLE IF NOT EXISTS AUTH_CODE (
                    CODE_ID     INTEGER PRIMARY KEY AUTOINCREMENT,
                    EMP_ID      TEXT NOT NULL REFERENCES EMPLOYEE(EMP_ID),
                    CODE_HASH   TEXT NOT NULL,
                    EXPIRES_AT  TEXT NOT NULL,
                    ATTEMPTS    INTEGER NOT NULL DEFAULT 0,
                    IS_USED     INTEGER NOT NULL DEFAULT 0,
                    CREATED_AT  TEXT NOT NULL                 
                );
                """);
        }

        public async Task InsertSeed()
        {
            using var conn = new SqliteConnection(connStr);
            await conn.OpenAsync();
            using var tx = conn.BeginTransaction();      // 시드 전체를 한 번에: 중간에 실패하면 전부 취소

            // 부서. 
            if (await conn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM DEPARTMENT", transaction: tx) == 0)
            {
                var deptSeed = new[]
                {
                    new { DeptCode = "100007", DeptName = "IT사업부",   IsUsed = true },
                    new { DeptCode = "100008", DeptName = "조직병리학", IsUsed = true },
                    new { DeptCode = "100009", DeptName = "세포병리학", IsUsed = true },
                };
                await conn.ExecuteAsync("""
                    INSERT INTO DEPARTMENT (DEPT_CODE, DEPT_NAME, IS_USED)
                    VALUES (@DeptCode, @DeptName, @IsUsed)
                    """, deptSeed, tx);
            }

            // 역할. 
            if (await conn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM ROLE", transaction: tx) == 0)
            {
                var roleSeed = new[]
                {
                    new { RoleCode = "RECEPTION", RoleName = "접수" },
                    new { RoleCode = "TECH",      RoleName = "검사" },
                    new { RoleCode = "APPROVER",  RoleName = "판독·승인" },
                    new { RoleCode = "ADMIN",     RoleName = "관리자" },
                };
                await conn.ExecuteAsync("""
                    INSERT INTO ROLE (ROLE_CODE, ROLE_NAME)
                    VALUES (@RoleCode, @RoleName)
                    """, roleSeed, tx);
            }

            // 메뉴.
            if (await conn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM MENU", transaction: tx) == 0)
            {
                var menuSeed = new[]
                {
                    new { MenuId = "A0001", MenuName = "검사 업무",   ParentId = (string?)null, SortOrder = 1,  ScreenKey = (string?)null,     IsUsed = true },
                    new { MenuId = "A0002", MenuName = "검사 접수",   ParentId = (string?)"A0001", SortOrder = 2,  ScreenKey = (string?)"OrderReception", IsUsed = true },
                    new { MenuId = "A0003", MenuName = "결과 입력",   ParentId = (string?)"A0001", SortOrder = 3,  ScreenKey = (string?)"ResultEntry",    IsUsed = true },
                    new { MenuId = "A0004", MenuName = "결과 승인",   ParentId = (string?)"A0001", SortOrder = 4,  ScreenKey = (string?)"ResultApproval", IsUsed = true },
                    new { MenuId = "S0001", MenuName = "시스템 관리", ParentId = (string?)null, SortOrder = 10, ScreenKey = (string?)null,     IsUsed = true },
                    new { MenuId = "S0002", MenuName = "사원 관리",   ParentId = (string?)"S0001", SortOrder = 11, ScreenKey = (string?)"EmployeeManage", IsUsed = true },
                };
                await conn.ExecuteAsync("""
                    INSERT INTO MENU (MENU_ID, MENU_NAME, PARENT_ID, SORT_ORDER, SCREEN_KEY, IS_USED)
                    VALUES (@MenuId, @MenuName, @ParentId, @SortOrder, @ScreenKey, @IsUsed)
                    """, menuSeed, tx);
            }

            // 역할별 메뉴 권한. 폴더(상위 메뉴)도 조회 권한 행을 둠 → 권한 JOIN 한 번으로 트리에 필요한 메뉴가 다 나옴
            if (await conn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM ROLE_MENU", transaction: tx) == 0)
            {
                // R(역할, 메뉴, 조회, 등록, 수정, 삭제)
                static object R(string role, string menu, bool read, bool create, bool update, bool delete)
                    => new { RoleCode = role, MenuId = menu, CanRead = read, CanCreate = create, CanUpdate = update, CanDelete = delete };

                var roleMenuSeed = new[]
                {
                    // 관리자: 전부
                    R("ADMIN", "A0001", true, false, false, false),
                    R("ADMIN", "A0002", true, true,  true,  true),
                    R("ADMIN", "A0003", true, true,  true,  true),
                    R("ADMIN", "A0004", true, true,  true,  true),
                    R("ADMIN", "S0001", true, false, false, false),
                    R("ADMIN", "S0002", true, true,  true,  true),

                    // 접수: 검사 접수 전체
                    R("RECEPTION", "A0001", true, false, false, false),
                    R("RECEPTION", "A0002", true, true,  true,  true),

                    // 검사: 접수 조회만, 결과 입력·수정 (삭제 없음)
                    R("TECH", "A0001", true, false, false, false),
                    R("TECH", "A0002", true, false, false, false),
                    R("TECH", "A0003", true, true,  true,  false),

                    // 판독·승인: 결과 조회만, 승인(수정)
                    R("APPROVER", "A0001", true, false, false, false),
                    R("APPROVER", "A0003", true, false, false, false),
                    R("APPROVER", "A0004", true, false, true,  false),
                };
                await conn.ExecuteAsync("""
                    INSERT INTO ROLE_MENU (ROLE_CODE, MENU_ID, CAN_READ, CAN_CREATE, CAN_UPDATE, CAN_DELETE)
                    VALUES (@RoleCode, @MenuId, @CanRead, @CanCreate, @CanUpdate, @CanDelete)
                    """, roleMenuSeed, tx);
            }

            await tx.CommitAsync();
        }

        public async Task InitializeAsync() {
            await CreateTable();
            await InsertSeed();
        }
    }
}
