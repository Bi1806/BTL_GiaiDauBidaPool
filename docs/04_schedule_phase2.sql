-- ============================================================
-- Giai đoạn 2: Cấu hình lịch thi đấu theo giải
-- Chạy trong Supabase > SQL Editor (sau 03_schedule_phase1.sql)
-- ============================================================

alter table public.tournaments
  add column if not exists match_duration_minutes integer not null default 45,
  add column if not exists break_minutes          integer not null default 5,
  add column if not exists min_rest_minutes       integer not null default 15,
  add column if not exists day_open_time          text not null default '08:00',
  add column if not exists day_close_time         text not null default '22:00',
  add column if not exists schedule_start_date    timestamptz;

do $$
begin
    if not exists (select 1 from pg_constraint where conname = 'chk_tournaments_match_duration') then
        alter table public.tournaments
            add constraint chk_tournaments_match_duration check (match_duration_minutes between 15 and 300);
    end if;
    if not exists (select 1 from pg_constraint where conname = 'chk_tournaments_break') then
        alter table public.tournaments
            add constraint chk_tournaments_break check (break_minutes between 0 and 120);
    end if;
    if not exists (select 1 from pg_constraint where conname = 'chk_tournaments_min_rest') then
        alter table public.tournaments
            add constraint chk_tournaments_min_rest check (min_rest_minutes between 0 and 240);
    end if;
end $$;

-- Lưu ý: nếu bật RLS, đảm bảo policy cho phép SELECT/UPDATE trên public.tournaments
-- để ứng dụng lưu cấu hình lịch được.
