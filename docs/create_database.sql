-- ============================================================
-- POOL TOURNAMENT MANAGEMENT - DATABASE SCHEMA (PostgreSQL/Supabase)
-- File: docs/create_database.sql
-- Mô tả: Tạo các bảng cho hệ thống quản lý giải đấu bida Pool
-- Lưu ý: Dự án sử dụng Supabase (PostgreSQL). Chạy trong Supabase SQL Editor.
-- ============================================================

-- Bật extension để sinh UUID
create extension if not exists "pgcrypto";

-- ------------------------------------------------------------
-- 1. Bảng users: tài khoản đăng nhập hệ thống
-- ------------------------------------------------------------
create table if not exists public.users (
    id            text primary key,                       -- mã người dùng (do ứng dụng quản lý)
    username      text not null unique,                    -- tên đăng nhập
    password_hash text not null,                           -- mật khẩu đã băm
    full_name     text not null default '',                -- họ tên hiển thị
    role          text not null default 'staff',           -- vai trò/phân quyền (vd: admin, staff)
    created_at    timestamptz not null default now()
);

-- ------------------------------------------------------------
-- 2. Bảng players: cơ thủ/người chơi
-- ------------------------------------------------------------
create table if not exists public.players (
    id         uuid primary key default gen_random_uuid(),
    full_name  text not null,                              -- họ tên cơ thủ
    phone      text not null default '',                   -- số điện thoại
    email      text not null default '',                   -- email
    rank_level text not null default '',                   -- hạng/trình độ (vd: A, B, C...)
    status     text not null default 'active',             -- trạng thái (active/inactive)
    avatar_url text not null default '',                   -- đường dẫn ảnh đại diện
    created_at timestamptz not null default now()
);

-- ------------------------------------------------------------
-- 3. Bảng tournaments: giải đấu
-- ------------------------------------------------------------
create table if not exists public.tournaments (
    id               uuid primary key default gen_random_uuid(),
    title            text not null,                        -- tên giải đấu
    description      text not null default '',             -- mô tả
    start_date       timestamptz not null,                 -- ngày bắt đầu
    end_date         timestamptz not null,                 -- ngày kết thúc
    max_participants integer not null default 0,           -- số lượng cơ thủ tối đa
    status           text not null default 'draft',        -- draft | ongoing | completed | cancelled
    -- Cấu hình lịch thi đấu (Giai đoạn 2)
    match_duration_minutes integer not null default 45,    -- thời lượng mặc định 1 trận (phút)
    break_minutes          integer not null default 5,     -- nghỉ giữa 2 trận trên cùng bàn (phút)
    min_rest_minutes       integer not null default 15,    -- nghỉ tối thiểu giữa 2 trận của 1 cơ thủ (phút)
    day_open_time          text not null default '08:00',  -- giờ mở cửa trong ngày (HH:mm)
    day_close_time         text not null default '22:00',  -- giờ đóng cửa trong ngày (HH:mm)
    schedule_start_date    timestamptz,                    -- ngày bắt đầu xếp lịch (NULL = start_date)
    created_at       timestamptz not null default now(),
    constraint chk_tournaments_status
        check (status in ('draft', 'ongoing', 'completed', 'cancelled')),
    constraint chk_tournaments_dates
        check (end_date >= start_date),
    constraint chk_tournaments_max_participants
        check (max_participants >= 0),
    constraint chk_tournaments_match_duration
        check (match_duration_minutes between 15 and 300),
    constraint chk_tournaments_break
        check (break_minutes between 0 and 120),
    constraint chk_tournaments_min_rest
        check (min_rest_minutes between 0 and 240)
);

-- ------------------------------------------------------------
-- 4. Bảng tournament_participants: cơ thủ đăng ký tham gia giải
-- ------------------------------------------------------------
create table if not exists public.tournament_participants (
    id            uuid primary key default gen_random_uuid(),
    tournament_id uuid not null references public.tournaments(id) on delete cascade,
    player_id     uuid not null references public.players(id) on delete restrict,
    registered_at timestamptz not null default now(),
    constraint uq_participants_tournament_player unique (tournament_id, player_id)
);

-- ------------------------------------------------------------
-- 5. Bảng groups: bảng đấu (vòng bảng) trong một giải
-- ------------------------------------------------------------
create table if not exists public.groups (
    id            uuid primary key default gen_random_uuid(),
    tournament_id uuid not null references public.tournaments(id) on delete cascade,
    group_name    text not null,                           -- tên bảng (A, B, C...)
    constraint uq_groups_tournament_name unique (tournament_id, group_name)
);

-- ------------------------------------------------------------
-- 6. Bảng group_players: cơ thủ thuộc bảng đấu + thống kê vòng bảng
-- ------------------------------------------------------------
create table if not exists public.group_players (
    id             uuid primary key default gen_random_uuid(),
    group_id       uuid not null references public.groups(id) on delete cascade,
    player_id      uuid not null references public.players(id) on delete restrict,
    matches_played integer not null default 0,             -- số trận đã đấu
    matches_won    integer not null default 0,             -- số trận thắng
    matches_lost   integer not null default 0,             -- số trận thua
    points         integer not null default 0,             -- điểm (thắng = 3)
    constraint uq_group_players_group_player unique (group_id, player_id),
    constraint chk_group_players_non_negative
        check (matches_played >= 0 and matches_won >= 0 and matches_lost >= 0 and points >= 0)
);

-- ------------------------------------------------------------
-- 7. Bảng matches: trận đấu (vòng bảng hoặc knockout)
-- ------------------------------------------------------------
create table if not exists public.matches (
    id             uuid primary key default gen_random_uuid(),
    tournament_id  uuid not null references public.tournaments(id) on delete cascade,
    group_id       uuid references public.groups(id) on delete set null, -- null nếu là trận knockout
    round_name     text not null,                          -- 'GROUP' hoặc 'KO_16','KO_8','KO_4','KO_2'
    match_number   integer not null default 0,             -- số thứ tự trận trong vòng
    player1_id     uuid references public.players(id) on delete set null,
    player2_id     uuid references public.players(id) on delete set null,
    winner_id      uuid references public.players(id) on delete set null,
    table_id       uuid,                                   -- FK thêm sau (bảng tables tạo ở bước 8)
    score_player1  integer not null default 0,
    score_player2  integer not null default 0,
    status             text not null default 'pending',    -- pending | ongoing | completed
    scheduled_time     timestamptz,                        -- thời điểm bắt đầu dự kiến
    scheduled_end_time timestamptz,                        -- thời điểm kết thúc dự kiến
    actual_start_time  timestamptz,                        -- thời điểm bắt đầu thực tế (giữ mốc đầu tiên)
    actual_end_time    timestamptz,                        -- thời điểm kết thúc thực tế
    referee_name       text,                               -- tên trọng tài ghi nhận khi gán bàn
    estimated_minutes  integer not null default 45,        -- thời lượng dự kiến (phút)
    constraint chk_matches_minutes check (estimated_minutes between 15 and 300),
    constraint chk_matches_status
        check (status in ('pending', 'ongoing', 'completed')),
    constraint chk_matches_scores_non_negative
        check (score_player1 >= 0 and score_player2 >= 0),
    constraint uq_matches_round_number
        unique (tournament_id, round_name, match_number)
);

-- ------------------------------------------------------------
-- 8. Bảng tables: bàn bida
-- ------------------------------------------------------------
create table if not exists public.tables (
    id               uuid primary key default gen_random_uuid(),
    table_name       text not null,                        -- tên bàn (duy nhất, không phân biệt hoa thường)
    status           text not null default 'available',    -- available | in_use | maintenance
    table_type       text not null default '',             -- loại bàn
    location         text not null default '',             -- vị trí/khu vực
    sort_order       integer not null default 0,           -- thứ tự hiển thị
    is_active        boolean not null default true,        -- đang hoạt động hay ngưng
    current_match_id uuid references public.matches(id) on delete set null, -- trận đang diễn ra trên bàn
    created_at       timestamptz not null default now(),
    updated_at       timestamptz not null default now(),
    constraint chk_tables_status
        check (status in ('available', 'in_use', 'maintenance')),
    constraint chk_tables_sort_order_non_negative
        check (sort_order >= 0)
);

-- Bổ sung FK matches.table_id -> tables.id (tạo sau vì vòng tham chiếu)
do $$
begin
    if not exists (
        select 1 from pg_constraint
        where conname = 'fk_matches_table' and conrelid = 'public.matches'::regclass
    ) then
        alter table public.matches
            add constraint fk_matches_table
            foreign key (table_id) references public.tables(id) on delete set null;
    end if;
end $$;

-- Không cho trùng tên bàn (không phân biệt hoa thường)
create unique index if not exists uq_tables_name_lower
    on public.tables (lower(table_name));

-- ------------------------------------------------------------
-- Index phục vụ truy vấn thường dùng
-- ------------------------------------------------------------
create index if not exists ix_matches_tournament on public.matches (tournament_id);
create index if not exists ix_matches_group      on public.matches (group_id);
create index if not exists ix_matches_status     on public.matches (status);
create index if not exists ix_groups_tournament  on public.groups (tournament_id);
create index if not exists ix_group_players_group on public.group_players (group_id);
create index if not exists ix_participants_tournament on public.tournament_participants (tournament_id);
create index if not exists ix_tables_status      on public.tables (status);
create index if not exists ix_tables_sort_order  on public.tables (sort_order);
create index if not exists ix_matches_scheduled_time on public.matches (scheduled_time);
create index if not exists ix_matches_table_schedule on public.matches (table_id, scheduled_time, scheduled_end_time);

-- ------------------------------------------------------------
-- GHI CHÚ NGHIỆP VỤ (tham chiếu từ mã nguồn)
-- ------------------------------------------------------------
-- - Trạng thái giải: draft -> ongoing -> completed/cancelled
-- - Trạng thái trận: pending -> ongoing -> completed
-- - Trạng thái bàn:  available <-> in_use / maintenance
-- - Luật điểm vòng bảng: thắng = 3 điểm, thua = 0 (PointsPerWin = 3)
-- - Luật trận: race-to-9 (ai đạt 9 ván trước thắng, không hòa)
-- - round_name: 'GROUP' cho vòng bảng; 'KO_16','KO_8','KO_4','KO_2' cho knockout
-- - Khi trận chuyển ongoing: gán table.current_match_id và tables.status = in_use
-- - Khi trận completed/giải phóng bàn: tables.current_match_id = null, status = available
-- ------------------------------------------------------------
-- KẾT THÚC
-- ------------------------------------------------------------
