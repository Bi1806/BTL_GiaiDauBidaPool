-- ============================================================
-- Bổ sung / chuẩn hóa thời gian lịch thi đấu (chạy sau 03 & 04).
-- Nguyên tắc: KHÔNG bao giờ dựng giờ giả nằm ngoài khung giờ hoặc
-- ngoài ngày bắt đầu/kết thúc của giải.
--  1) Trận 'ongoing' thiếu giờ: lấy thời điểm gán bàn thực tế
--     (tables.updated_at), kẹt về trong khung giờ/ngày của giải.
--  2) Trận 'completed' thiếu giờ: KHÔNG tự dựng giả (để tránh chồng
--     lịch cơ thủ/bàn và lệch khung giờ); ứng dụng sẽ bổ sung slot
--     hợp lệ qua TournamentService.BackfillPlayedMatchTimesAsync().
--  3) Trận đã có lịch nhưng nằm ngoài khung/ngày giải: xóa lịch sai
--     để TournamentService.NormalizeScheduleWindowAsync() xếp lại
--     đúng khung, có nghỉ bàn/nghỉ cơ thủ và không trùng liên giải.
-- ============================================================

with ongoing as (
    select m.id,
           m.tournament_id,
           m.estimated_minutes,
           t.day_open_time,
           t.day_close_time,
           t.end_date,
           greatest(coalesce(t.schedule_start_date, t.start_date), t.start_date) as allowed_start,
           tb.updated_at as table_updated_at,
           tb.current_match_id
      from public.matches m
      join public.tournaments t on t.id = m.tournament_id
      left join public.tables tb on tb.id = m.table_id
     where m.scheduled_time is null
       and m.status = 'ongoing'
       and m.player1_id is not null
       and m.player2_id is not null
       and m.table_id is not null
       and tb.current_match_id = m.id
       and tb.updated_at between now() - interval '24 hours' and now() + interval '5 minutes'
),
clamped as (
    select id,
           estimated_minutes,
           day_open_time,
           day_close_time,
           (table_updated_at at time zone 'Asia/Ho_Chi_Minh') as local_ts,
           greatest(
               least((table_updated_at at time zone 'Asia/Ho_Chi_Minh')::date, end_date::date),
               allowed_start::date
           ) as d
      from ongoing
),
slots as (
    select id,
           greatest(coalesce(estimated_minutes, 45), 15) as dur,
           greatest(
               (d + day_open_time::time)::timestamp,
               least(
                   local_ts,
                   (d + day_close_time::time - make_interval(mins => greatest(coalesce(estimated_minutes, 45), 15)))::timestamp
               )
           ) at time zone 'Asia/Ho_Chi_Minh' as start_ts
      from clamped
)
update public.matches m
   set scheduled_time     = s.start_ts,
       scheduled_end_time = s.start_ts + make_interval(mins => greatest(coalesce(m.estimated_minutes, 45), 15)),
       estimated_minutes  = greatest(coalesce(m.estimated_minutes, 45), 15)
  from slots s
 where m.id = s.id;

-- Dọn lịch ngoài khung giờ / ngày của giải
update public.matches m
   set scheduled_time     = null,
       scheduled_end_time = null
  from public.tournaments t
 where m.tournament_id = t.id
   and m.scheduled_time is not null
   and (
       (m.scheduled_time at time zone 'Asia/Ho_Chi_Minh')::time < coalesce(t.day_open_time, '08:00')::time
       or (coalesce(m.scheduled_end_time, m.scheduled_time + make_interval(mins => coalesce(m.estimated_minutes, 45)))
           at time zone 'Asia/Ho_Chi_Minh')::time > coalesce(t.day_close_time, '22:00')::time
       or (m.scheduled_time at time zone 'Asia/Ho_Chi_Minh')::date
           < greatest(coalesce(t.schedule_start_date, t.start_date), t.start_date)::date
       or (coalesce(m.scheduled_end_time, m.scheduled_time + make_interval(mins => coalesce(m.estimated_minutes, 45)))
           at time zone 'Asia/Ho_Chi_Minh')::date > t.end_date::date
   );
