-- Chạy từng câu trong Supabase > SQL Editor.
-- Câu nào báo "already exists" thì bỏ qua. Câu nào báo lỗi dữ liệu cũ thì dọn dữ liệu rồi chạy lại.

-- 1. Không cho phép trùng tên bàn (không phân biệt hoa thường)
create unique index if not exists uq_tables_name_lower
  on tables (lower(table_name));

-- 2. Giới hạn giá trị trạng thái bàn
alter table tables
  add constraint chk_tables_status
  check (status in ('available', 'in_use', 'maintenance'));

-- 3. Khóa ngoại tới trận đấu đang diễn ra (xóa trận sẽ tự động gỡ khỏi bàn)
alter table tables
  add constraint fk_tables_current_match
  foreign key (current_match_id) references matches(id) on delete set null;

-- 4. Index phục vụ lọc và sắp xếp
create index if not exists ix_tables_status on tables (status);
create index if not exists ix_tables_sort_order on tables (sort_order);
