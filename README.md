# Arrow Maze

## 1. Bạn chọn game nào, và vì sao?

Em chọn **Maze Out! – Tap Puzzle** vì game có cơ chế đơn giản, dễ tiếp cận nhưng có chiều sâu trong cách thiết kế màn chơi. Chỉ với một thao tác chạm, người chơi phải quan sát hướng di chuyển, xác định vật cản và suy luận thứ tự giải phóng các mũi tên.

Trước đây, em cũng từng nghiên cứu một project có cơ chế tương tự. Với kinh nghiệm phát triển Puzzle Game bằng Unity, em nhận thấy đây là lựa chọn phù hợp để nhanh chóng xây dựng prototype, đồng thời có tiềm năng mở rộng nội dung mà không cần thay đổi nhiều về core gameplay.

Em đặt tên cho prototype của mình là **Arrow Maze**.

## 2. Bạn làm được gì, chưa làm được gì?

### Đã hoàn thành

- **Core Gameplay:** Tutorial, tương tác với mũi tên, xử lý di chuyển và va chạm, thắng, thua, chơi lại, hồi sinh, chuyển màn và lưu tiến độ.
- **Game Architecture:** Sử dụng Finite State Machine (FSM) để quản lý trạng thái gameplay và tách LevelData khỏi code thông qua LevelConfig.
- **Level Design Tools:** Xây dựng Level Studio hỗ trợ thiết kế thủ công, nhập dữ liệu, kiểm tra nghiệm, đánh giá độ khó, tự động sinh và chơi thử màn chơi.
- **Player Experience:** Bổ sung Zoom & Pan, thiết kế UI và cải thiện Game Feel thông qua animation, âm thanh, rung và các hiệu ứng phản hồi khi người chơi tương tác.
- **AI-assisted Development:** Sử dụng AI hỗ trợ nghiên cứu, lập trình, kiểm thử và tạo một số asset phục vụ thiết kế UI.

### Chưa hoàn thành

Hiện tại, em chưa có cơ hội kiểm chứng mức độ hấp dẫn của game và thu thập phản hồi UX từ một nhóm người chơi thực tế.

Hệ thống đánh giá độ khó vẫn chủ yếu dựa trên cấu trúc màn chơi và thuật toán, chưa được hiệu chỉnh bằng dữ liệu hành vi người chơi. Nên có thể dẫn đến đánh giá chưa chuẩn về độ khó của màn chơi

## 3. Màn 5 khó hơn màn 1 ở chỗ nào? Bạn tăng độ khó bằng cách nào?

Màn 1 được thiết kế để giúp người chơi làm quen với cơ chế chính. Board 5×5 có 3 mũi tên, cả ba đều có thể giải được ngay từ đầu. Em cũng gắn thêm tutorial để hướng dẫn người chơi.

Màn 5 khó hơn chủ yếu do cấu trúc phụ thuộc giữa các mũi tên, không chỉ vì kích thước board lớn hơn. Ngay từ đầu chỉ 6 trong tổng số 162 mũi tên có thể thoát, có mũi tên bị tới 18 mũi tên khác chắn trên đường đi. Người chơi phải quan sát hướng mũi tên, xác định vật cản và suy luận thứ tự giải các mũi tên.

### So sánh năm màn chơi

Số liệu được đo trực tiếp từ dữ liệu năm màn trong LevelConfig.

| Tiêu chí | Màn 1 | Màn 2 | Màn 3 | Màn 4 | Màn 5 |
|---|---:|---:|---:|---:|---:|
| Nhãn trên HUD | Easy | Easy | Normal | Hard | Super Hard |
| Kích thước board | 5×5 | 10×12 | 31×31 | 23×25 | 35×49 |
| Số mũi tên | 3 | 10 | 23 | 55 | 162 |
| Số mũi tên giải được sớm | 3/3 (100%) | 3/10 (30%) | 9/23 (39%) | 4/55 (7%) | 6/162 (4%) |
| Số tầng phụ thuộc | 1 | 7 | 5 | 14 | 40 |
| Số mũi tên chắn đường nhiều nhất | 0 | 3 | 9 | 10 | 18 |
| Số lần gấp khúc trung bình | 1,3 | 4,4 | 1,3 | 5,5 | 4,5 |
| Tỷ lệ ô có mũi tên | 68% | 96% | 28% | 97% | 99,8% |

- **Số tầng phụ thuộc:** số lượt cần để gỡ hết board, nếu mỗi lượt gỡ tất cả mũi tên đang thoát được.
- **Số mũi tên chắn đường nhiều nhất:** số mũi tên khác nằm trên đường thoát của mũi tên bị chặn nhiều nhất lúc bắt đầu.
- Màn 3 được vẽ theo hình chiếc giày cao gót trên lưới 31×31, nên phần lớn lưới để trống.

### Phương pháp tăng độ khó

Em tăng độ khó bằng các yếu tố sau:

- Giảm số lựa chọn hợp lệ, giảm số lượng mũi tên có thể thoát ở lượt đầu tiên để người chơi mất thời gian suy luận hơn
- Tăng sự phụ thuộc lẫn nhau giữa các mũi tên. Phải giải mũi tên này mới tiếp tới mũi tên khác được
- Mũi tên dài và gấp khúc hơn, nhằm tạo cảm giác khó định hướng và chắn đường các mũi tên khác
- Thiết kế board kín hơn, ít khoảng trống để định hướng.
- Mỗi màn có 3 tim. Chạm vào một mũi tên đang bị chặn lần đầu sẽ mất 1 tim.
- Màn Super Hard hiển thị thêm viền cảnh báo để người chơi chuẩn bị tâm lý.

## 4. Nếu có thêm 1 tuần, bạn làm gì trước tiên?

Nếu có thêm một tuần, ưu tiên đầu tiên của em là tổ chức playtest với một nhóm người chơi thực tế để đánh giá UI, Game Feel, đường cong độ khó và mức độ hấp dẫn của gameplay.

Em sẽ thu thập các chỉ số như:

- Tỷ lệ vượt màn.
- Số lượt chơi cần thiết để vượt màn.
- Thời gian hoàn thành trung bình.
- Số lần thao tác sai trung bình.
- Tỷ lệ người chơi bỏ cuộc tại từng màn.
- Tỷ lệ sử dụng hồi sinh.

Dựa trên kết quả thu được, em sẽ hiệu chỉnh hệ thống đánh giá độ khó, cải thiện những vấn đề ảnh hưởng trực tiếp đến trải nghiệm người chơi và tối ưu Level Generator để tạo ra các màn chơi đa dạng, phù hợp hơn.

Mục tiêu của em không chỉ là tăng số lượng màn chơi mà còn đảm bảo chất lượng nội dung trước khi tiếp tục mở rộng sản phẩm.