# Arrow Maze

## 1. Bạn chọn game nào, và vì sao?

Em chọn **Maze Out! – Tap Puzzle** vì game có cơ chế đơn giản, dễ tiếp cận nhưng có chiều sâu trong cách thiết kế màn chơi. Chỉ với một thao tác chạm, người chơi phải quan sát hướng di chuyển, xác định vật cản và suy luận thứ tự giải phóng các mũi tên.

Trước đây, em cũng từng tham gia nghiên cứu một project có cơ chế tương tự. Với kinh nghiệm phát triển Puzzle Game bằng Unity, em nhận thấy đây là lựa chọn phù hợp để nhanh chóng xây dựng prototype, đồng thời có tiềm năng mở rộng nội dung mà không cần thay đổi nhiều về core gameplay.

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

Hệ thống đánh giá độ khó vẫn chủ yếu dựa trên cấu trúc màn chơi và thuật toán, chưa được hiệu chỉnh bằng dữ liệu hành vi người chơi.

## 3. Màn 5 khó hơn màn 1 ở chỗ nào? Bạn tăng độ khó bằng cách nào?

Màn 1 được thiết kế để giúp người chơi làm quen với cơ chế chính. Cả ba mũi tên đều có thể thoát ngay từ đầu mà không cản trở nhau.

Màn 5 khó hơn chủ yếu do cấu trúc phụ thuộc giữa các mũi tên, không chỉ vì kích thước board lớn hơn. Ngay từ đầu, 25 trong tổng số 33 mũi tên đang bị chặn, yêu cầu người chơi quan sát, xác định vật cản và suy luận thứ tự di chuyển phù hợp.

### So sánh độ khó

| Tiêu chí | Màn 1 | Màn 5 |
|---|---:|---:|
| Kích thước board | 5×5 | 16×16 |
| Số mũi tên | 3 | 33 |
| Thoát được ngay từ đầu | 3/3 (100%) | 8/33 (24,2%) |
| Dependency Depth | 1 | 8 |
| Board Density | 68% | 100% |
| Difficulty Score | 9,5 | 72,2 |
| Difficulty Tier | Easy | Super Hard |

### Phương pháp tăng độ khó

Em tập trung vào ba yếu tố chính:

- **Tăng chiều sâu phụ thuộc:** Một mũi tên phải thoát trước để giải phóng đường đi cho những mũi tên khác.
- **Giảm số lựa chọn hợp lệ:** Có thời điểm màn 5 còn chín mũi tên nhưng chỉ hai mũi tên có thể thoát.
- **Tăng số lượng mũi tên và mật độ:** Board được lấp đầy hơn, đòi hỏi người chơi quan sát và xác định vật cản cẩn thận hơn.

Để đánh giá độ khó một cách nhất quán, em xây dựng hệ thống tính điểm từ 0–100 dựa trên năm tiêu chí:

| Tiêu chí | Trọng số |
|---|---:|
| Wave Pressure — Mức độ hạn chế lựa chọn hợp lệ | 30% |
| Dependency Depth — Chiều sâu phụ thuộc | 25% |
| Arrow Count — Số lượng mũi tên | 20% |
| Mean Bends — Độ uốn khúc trung bình | 15% |
| Board Density — Mật độ chiếm dụng board | 10% |

Điểm độ khó của năm màn tăng dần:

**9,5 → 38,7 → 44,4 → 63,0 → 72,2**

Em sử dụng Level Validator và Solver để kiểm tra tính hợp lệ và khả năng giải của các màn chơi. Cả năm màn hiện tại đều có nghiệm. Tuy nhiên, công thức đánh giá độ khó vẫn chưa được hiệu chỉnh bằng dữ liệu người chơi thực tế.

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