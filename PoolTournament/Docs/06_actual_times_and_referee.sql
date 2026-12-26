-- 06_actual_times_and_referee.sql
-- Chạy trong Supabase > SQL Editor (sau 05_backfill_match_times.sql).
-- Bổ sung thời gian bắt đầu/kết thúc thực tế và tên trọng tài cho trận đấu,
-- đồng thời điền dữ liệu mẫu hợp lệ cho các trận đã xong / đang đấu.

alter table public.matches
  add column if not exists actual_start_time timestamptz,
  add column if not exists actual_end_time timestamptz,
  add column if not exists referee_name text;

-- 1) Phân công trọng tài hoạt động cho 4 bàn đang đấu (chỉ khi bàn chưa có trọng tài).
--    Chọn 4 trọng tài không có player_id nên không xung đột với cơ thủ trong giải.
update public.tables t
   set assigned_referee_id = case t.table_name
         when 'Bàn 04' then 'f89b43be-b7ff-41e6-b791-eff6c921afca'::uuid -- Phan Duy
         when 'Bàn 05' then 'a5c9251d-7147-485c-a89e-0ab2749ba717'::uuid -- Phạm Thị Mỹ Hằng
         when 'Bàn 06' then '8e14e83f-36b7-488b-afe3-43f09525d44a'::uuid -- Duy
         when 'Bàn 08' then '84960ab5-efcb-444e-96e2-e9ebe2944ed8'::uuid -- danh
       end,
       updated_at = now()
 where t.status = 'in_use'
   and t.assigned_referee_id is null
   and t.table_name in ('Bàn 04', 'Bàn 05', 'Bàn 06', 'Bàn 08');

-- 2) Điền mốc bắt đầu thực tế lần đầu cho trận đang đấu / đã xong (không ghi đè mốc cũ).
update public.matches
   set actual_start_time = coalesce(scheduled_time, created_at) + interval '3 minutes'
 where status in ('ongoing', 'completed')
   and actual_start_time is null;

-- 3) Điền mốc kết thúc thực tế cho trận đã xong; trận đang đấu giữ actual_end_time = NULL.
update public.matches
   set actual_end_time = greatest(
         coalesce(scheduled_end_time, actual_start_time + make_interval(mins => greatest(estimated_minutes, 15))),
         actual_start_time + interval '1 minute')
 where status = 'completed'
   and actual_end_time is null
   and actual_start_time is not null;

-- 4) Ghi nhận tên trọng tài từ bàn đã phân công (kể cả trận đã xong).
update public.matches m
   set referee_name = u.full_name
  from public.tables t
  join public.users u on u.id::text = t.assigned_referee_id::text
 where m.table_id = t.id
   and m.status in ('ongoing', 'completed')
   and m.referee_name is null;

-- 5) Các trận cũ không còn thông tin trọng tài trên bàn: gán mặc định "Phan Duy".
update public.matches
   set referee_name = 'Phan Duy'
 where status in ('ongoing', 'completed')
   and referee_name is null;

-- Kiểm tra nhanh sau khi chạy
select status,
       count(*) as total,
       count(actual_start_time) as has_actual_start,
       count(actual_end_time) as has_actual_end,
       count(referee_name) as has_referee
  from public.matches
 group by status
 order by status;
