# Arrow Maze

## 1. Bạn chọn game nào, và vì sao?

Em chọn **Maze Out! – Tap Puzzle** vì game có cơ chế tương tác đơn giản, dễ tiếp cận nhưng có chiều sâu trong thiết kế màn chơi. Chỉ với một thao tác chạm, người chơi phải quan sát hướng di chuyển, xác định vật cản và suy luận thứ tự giải phóng các mũi tên.

Trong giới hạn 72 giờ, em nhận thấy đây là lựa chọn phù hợp với kinh nghiệm phát triển Puzzle Game bằng Unity và những kiến thức em đã tích lũy từ các dự án trước đó.

Bên cạnh việc hoàn thiện một prototype chơi được, em muốn nghiên cứu sâu hơn về khả năng sản xuất nội dung, đặc biệt là thiết kế màn chơi, đánh giá độ khó và tự động sinh level. Đây cũng là những lĩnh vực em quan tâm trong quá trình phát triển game puzzle.

Em đặt tên cho prototype của mình là **Arrow Maze**.

## 2. Bạn làm được gì, chưa làm được gì?

### Đã hoàn thành

Em đã hoàn thiện một prototype có thể chơi từ đầu đến cuối với năm màn chơi được lựa chọn và sắp xếp theo độ khó tăng dần dự kiến.

Những nội dung em tập trung phát triển và cải tiến gồm:

- **Gameplay & Architecture:** Hoàn thiện luồng chơi, quản lý trạng thái bằng FSM, lưu tiến độ và tổ chức dữ liệu màn chơi độc lập với code.
- **Level Design Tools:** Phát triển Level Studio hỗ trợ thiết kế thủ công, kiểm tra nghiệm, đánh giá độ khó, tự động sinh và chơi thử màn chơi.
- **Player Experience:** Thiết kế UI, bổ sung Zoom & Pan, animation, âm thanh, rung và các hiệu ứng phản hồi khi người chơi tương tác.
- **AI-assisted Development:** Sử dụng AI hỗ trợ nghiên cứu, triển khai, kiểm thử và tạo asset, đồng thời trực tiếp xác định yêu cầu, lựa chọn giải pháp và đánh giá kết quả.

### Chưa hoàn thành

- **Level Design:** Level Generator đã đáp ứng các tiêu chí kỹ thuật nhưng chưa kiểm soát tốt sự đa dạng, pattern và ý đồ thiết kế của từng màn chơi.
- **Game Balance:** Hệ thống đánh giá độ khó vẫn dựa chủ yếu trên thuật toán, chưa được hiệu chỉnh bằng dữ liệu người chơi thực tế.
- **Player Experience:** Chưa có đợt playtest có hệ thống để kiểm chứng mức độ hấp dẫn, chất lượng trải nghiệm và đường cong độ khó của game.

## 3. Màn 5 khó hơn màn 1 ở chỗ nào? Bạn tăng độ khó bằng cách nào?

Màn 1 được thiết kế để giúp người chơi làm quen với cơ chế chính. Board 5×5 có 3 mũi tên, cả ba đều có thể giải được ngay từ đầu. Em cũng gắn thêm tutorial để hướng dẫn người chơi.

Màn 5 khó hơn chủ yếu do cấu trúc phụ thuộc giữa các mũi tên, không chỉ vì kích thước board lớn hơn. Ngay từ đầu chỉ 6 trong tổng số 162 mũi tên có thể thoát, có mũi tên bị tới 18 mũi tên khác chắn trên đường đi. Người chơi phải quan sát hướng mũi tên, xác định vật cản và suy luận thứ tự giải các mũi tên.

### So sánh năm màn chơi

Số liệu được đo trực tiếp từ dữ liệu năm màn trong LevelConfig.

| Tiêu chí | Màn 1 | Màn 2 | Màn 3 | Màn 4 | Màn 5 |
|---|---:|---:|---:|---:|---:|
| Nhãn trên HUD | Easy | Easy | Normal | Hard | Super Hard |
| Kích thước board | 5×5 | 10×12 | 31×31 | 48×48 | 35×49 |
| Số mũi tên | 3 | 10 | 23 | 95 | 162 |
| Số mũi tên giải được sớm | 3/3 (100%) | 3/10 (30%) | 9/23 (39%) | 20/95 (21%) | 6/162 (4%) |
| Số tầng phụ thuộc | 1 | 7 | 5 | 36 | 40 |
| Số mũi tên chắn đường nhiều nhất | 0 | 3 | 9 | 13 | 18 |
| Số lần gấp khúc trung bình | 1,3 | 4,4 | 1,3 | 2,4 | 4,5 |
| Tỷ lệ ô có mũi tên | 68% | 96% | 28% | 32% | 99,8% |

- **Số tầng phụ thuộc:** số lượt cần để gỡ hết board, nếu mỗi lượt gỡ tất cả mũi tên đang thoát được.
- **Số mũi tên chắn đường nhiều nhất:** số mũi tên khác nằm trên đường thoát của mũi tên bị chặn nhiều nhất lúc bắt đầu.
- Màn 3 và màn 4 được vẽ theo hình chiếc giày cao gót và đĩa bay trên lưới 31×31 và 48×48, nên phần lớn lưới để trống.

### Phương pháp tăng độ khó

Em tăng độ khó bằng các yếu tố sau:

- Hạn chế tỷ lệ lựa chọn hợp lệ, đặc biệt ở những màn có độ khó cao, khiến người chơi phải quan sát và suy luận nhiều hơn để tìm được nước đi phù hợp.

- Tăng chiều sâu và mức độ phụ thuộc giữa các mũi tên, yêu cầu người chơi xác định thứ tự giải phóng phù hợp.

- Tăng số lượng mũi tên, kích thước board, mật độ và độ uốn khúc để tạo thêm thử thách về khả năng quan sát.

- Đa dạng hóa hình dạng bàn chơi và cách bố trí mũi tên. Màn 3 và màn 4 sử dụng các hình dạng đặc biệt, trong khi màn 5 tập trung vào cấu trúc đan xen, mật độ cao và nhiều tầng phụ thuộc.


Bên cạnh đó, giới hạn ba tim khiến các thao tác sai có ảnh hưởng lớn hơn đến khả năng hoàn thành những màn chơi phức tạp. Màn Super Hard hiển thị thêm viền cảnh báo để tạo tâm lý cho người chơi.

## 4. Nếu có thêm 1 tuần, bạn làm gì trước tiên?

Nếu có thêm một tuần, ưu tiên hàng đầu của em là nghiên cứu và nâng cao chất lượng cho hệ thống Level Design và Level Generator.

Hiện tại, công cụ đã có thể tự động sinh ra các màn chơi hợp lệ, có nghiệm và đúng độ khó yêu cầu. Tuy nhiên, sự đa dạng và ý đồ thiết kế trong từng màn chơi vẫn còn hạn chế.

Do đó, em dự định nghiên cứu cách thiết kế màn chơi từ các tựa game puzzle khác để mở rộng khả năng sinh level theo Shape (hình dáng) và Pattern (quy luật). Đồng thời, em muốn thử nghiệm phương pháp Kishōtenketsu để xây dựng tiến trình dẫn dắt người chơi từ lúc làm quen, phát triển kỹ năng cho đến khi gặp thử thách.

Bên cạnh đó, em sẽ tổ chức playtest và đo lường các chỉ số như tỷ lệ vượt màn, thời gian hoàn thành, số lần thao tác sai và tỷ lệ bỏ cuộc. Dữ liệu này sẽ giúp em hiệu chỉnh lại thuật toán đánh giá độ khó và tối ưu Level Generator.

Mục tiêu cuối cùng của em không chỉ là tự động hóa việc tạo màn chơi, mà còn giúp công cụ sinh ra những màn chơi có ý đồ rõ ràng, đa dạng và mang lại trải nghiệm cuốn hút hơn cho người chơi.
như vậy ổn hơn không