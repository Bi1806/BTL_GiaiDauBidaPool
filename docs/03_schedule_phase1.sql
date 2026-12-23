-- ============================================================
-- Giai đoạn 1: Lịch thi đấu (chạy trong Supabase > SQL Editor)
-- Bổ sung cột thời lượng/kết thúc dự kiến cho bảng matches
-- ============================================================

alter table public.matches
  add column if not exists scheduled_end_time timestamptz,
  add column if not exists estimated_minutes integer not null default 45;

-- Đồng bộ dữ liệu cũ đã có scheduled_time nhưng chưa có scheduled_end_time
update public.matches
   set scheduled_end_time = scheduled_time + interval '45 minutes'
 where scheduled_time is not null
   and scheduled_end_time is null;

do $$
begin
    if not exists (select 1 from pg_constraint where conname = 'chk_matches_minutes') then
        alter table public.matches
            add constraint chk_matches_minutes check (estimated_minutes between 15 and 300);
    end if;
end $$;

create index if not exists ix_matches_scheduled_time on public.matches (scheduled_time);
create index if not exists ix_matches_table_schedule on public.matches (table_id, scheduled_time, scheduled_end_time);

-- Lưu ý: nếu bật RLS, đảm bảo policy cho phép SELECT/UPDATE trên public.matches
-- để ứng dụng (publishable key) đọc/ghi lịch được.
