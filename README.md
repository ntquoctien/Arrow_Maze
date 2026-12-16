## 1. Bạn chọn game nào, và vì sao?

Em chọn **Maze Out! – Tap Puzzle** vì game có cơ chế đơn giản, dễ tiếp cận nhưng có chiều sâu trong cách thiết kế màn chơi. Chỉ với một thao tác chạm, người chơi phải quan sát hướng di chuyển, xác định vật cản và suy luận thứ tự giải phóng các mũi tên. Em đặt tên cho prototype của mình là **Arrow Maze**.

Với kinh nghiệm phát triển Puzzle Game bằng Unity, em nhận thấy cơ chế này phù hợp để nhanh chóng xây dựng prototype, đồng thời có tiềm năng mở rộng nội dung mà không cần thay đổi nhiều về core gameplay.

## 2. Bạn làm được gì, chưa làm được gì?

Em đã hoàn thành:

- **Core Gameplay:** Tutorial, tương tác với mũi tên, xử lý di chuyển và va chạm, thắng, thua, chơi lại, hồi sinh, chuyển màn và lưu tiến độ.
- **Game Architecture:** Sử dụng Finite State Machine (FSM) để quản lý trạng thái gameplay và tách LevelData khỏi code thông qua LevelConfig.
- **Level Design Tools:** Xây dựng các công cụ thiết kế, kiểm tra nghiệm, nhập dữ liệu, đánh giá, sắp xếp và tự động sinh màn chơi.
- **Player Experience:** Bổ sung Zoom & Pan, thiết kế UI, animation, âm thanh, rung và các hiệu ứng phản hồi khi người chơi tương tác.
- **AI Integration:** Sử dụng AI hỗ trợ nghiên cứu, lập trình, kiểm thử và tạo một số asset phục vụ thiết kế UI.

Hiện tại, em chưa có cơ hội đánh giá mức độ hấp dẫn của game và thu thập phản hồi UX từ một nhóm người chơi thực tế. Hệ thống đánh giá độ khó vẫn chủ yếu dựa trên cấu trúc màn chơi và thuật toán, chưa được hiệu chỉnh bằng dữ liệu hành vi người chơi.

## 3. Màn 5 khó hơn màn 1 ở chỗ nào? Bạn tăng độ khó bằng cách nào?

Màn 1 là Tutorial Level với board 5×5 và ba mũi tên không cản trở nhau, giúp người chơi làm quen với cơ chế chính mà không lo mắc lỗi.

Màn 5 sử dụng board 13×10 với chín mũi tên đan xen tạo thành hình trái tim. Chỉ một mũi tên có thể thoát ngay từ đầu, yêu cầu người chơi quan sát, xác định vật cản và suy luận thứ tự di chuyển phù hợp.

| Tiêu chí | Màn 1 | Màn 5 |
|---|---:|---:|
| Kích thước board | 5×5 | 13×10 |
| Số mũi tên | 3 | 9 |
| Tỷ lệ thoát được ban đầu | 100% | 11,1% |
| Dependency Depth | 1 | 6 |
| Mean Bends | 1,33 | 4,56 |
| Difficulty Score | 9,50 | 51,97 |
| Difficulty Tier | Easy | Hard |

Em xây dựng hệ thống đánh giá độ khó dựa trên năm tiêu chí:

- **Dependency Depth (25%):** Chiều sâu phụ thuộc giữa các mũi tên.
- **Wave Pressure (30%):** Mức độ hạn chế lựa chọn hợp lệ trong quá trình giải.
- **Arrow Count (20%):** Số mũi tên cần giải phóng.
- **Mean Bends (15%):** Mức độ uốn khúc trung bình.
- **Board Density (10%):** Tỷ lệ ô được mũi tên chiếm dụng.

Em sử dụng Difficulty Analyzer và Level Pacing Tool để đánh giá, phân loại và sắp xếp màn chơi. Đồng thời, Level Validator kết hợp với Solver giúp kiểm tra tính hợp lệ và đảm bảo các màn chơi đều có nghiệm.

## 4. Nếu có thêm 1 tuần, bạn làm gì trước tiên?

