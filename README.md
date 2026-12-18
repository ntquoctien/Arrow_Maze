# Arrow Maze

## 1. Bạn chọn game nào, và vì sao?

Em chọn Maze Out! – Tap Puzzle vì game có cơ chế tương tác đơn giản, dễ tiếp cận nhưng có chiều sâu trong thiết kế màn chơi. Chỉ với một thao tác chạm, người chơi phải quan sát hướng di chuyển, xác định vật cản và suy luận thứ tự giải phóng các mũi tên.

Trong giới hạn 72 giờ, đây là lựa chọn phù hợp với kinh nghiệm phát triển game bằng Unity của em, đồng thời cho phép em tập trung nghiên cứu sâu hơn về thiết kế màn chơi, đánh giá độ khó và tự động sinh level.

Em đặt tên cho prototype của mình là **Arrow Maze**.

## 2. Bạn làm được gì, chưa làm được gì?

### Đã hoàn thành

Em đã hoàn thiện một prototype có thể chơi từ đầu đến cuối với năm màn chơi được lựa chọn và sắp xếp theo độ khó tăng dần dự kiến.

- **Core Gameplay**: Tutorial, tương tác với mũi tên, xử lý di chuyển và va chạm, thắng, thua, chơi lại, hồi sinh, chuyển màn và lưu tiến độ từng lượt chơi.
- **Game Architecture**: Quản lý trạng thái gameplay bằng FSM, tổ chức dữ liệu màn chơi độc lập thông qua LevelData và LevelConfig, cho phép thêm màn mới mà không cần sửa code gameplay.
- **Level Design Tools**: Phát triển Level Studio hỗ trợ thiết kế thủ công, kiểm tra nghiệm, đánh giá độ khó, tự động sinh và chơi thử màn chơi.
- **Player Experience**: Thiết kế UI, Zoom & Pan, animation, âm thanh, rung và các hiệu ứng phản hồi khi người chơi tương tác.

Trong quá trình phát triển, em có kế thừa một phần mã nguồn xử lý gameplay từ dự án trước mà em từng tham gia. Dựa trên hiểu biết về cơ chế vận hành của bàn chơi và các mũi tên, em tích hợp, điều chỉnh và phát triển thêm các tính năng phù hợp với Arrow Maze. Em cũng sử dụng AI để hỗ trợ nghiên cứu, triển khai, kiểm thử và tạo asset. Chi tiết về phạm vi kế thừa và quá trình sử dụng AI được trình bày trong AI-Log.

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
| Mũi tên có thể thoát ngay từ đầu | 3/3 (100%) | 3/10 (30%) | 9/23 (39%) | 20/95 (21%) | 6/162 (4%) |
| Số tầng phụ thuộc | 1 | 7 | 5 | 36 | 40 |
| Số vật cản tối đa trên một đường thoát | 0 | 3 | 9 | 13 | 18 |
| Số lần gấp khúc trung bình | 1,3 | 4,4 | 1,3 | 2,4 | 4,5 |
| Tỷ lệ ô có mũi tên | 68% | 96% | 28% | 32% | 99,8% |


Trong quá trình sắp xếp màn chơi, em kết hợp nhiều tiêu chí thay vì yêu cầu từng chỉ số phải tăng dần qua mỗi màn. Ví dụ, màn 3 có ít tầng phụ thuộc hơn màn 2 nhưng số lượng mũi tên tăng từ 10 lên 23, phạm vi quan sát lớn hơn và bố cục chuyển sang hình dạng đặc biệt. Qua đó, em muốn tạo sự thay đổi trong cách người chơi tiếp cận và giải quyết thử thách.

- **Số tầng phụ thuộc:** số lượt cần để gỡ hết board, nếu mỗi lượt gỡ tất cả mũi tên đang thoát được.
- **Số mũi tên chắn đường nhiều nhất:** số mũi tên khác nằm trên đường thoát của mũi tên bị chặn nhiều nhất lúc bắt đầu.
- Màn 3 và màn 4 được vẽ theo hình chiếc giày cao gót và đĩa bay trên lưới 31×31 và 48×48, nên phần lớn lưới để trống.

### Phương pháp tăng độ khó

Em tăng độ khó bằng các yếu tố sau:

- Hạn chế tỷ lệ lựa chọn hợp lệ, đặc biệt ở những màn có độ khó cao, khiến người chơi phải quan sát và suy luận nhiều hơn để tìm được nước đi phù hợp.

- Tăng chiều sâu và mức độ phụ thuộc giữa các mũi tên, yêu cầu người chơi xác định thứ tự giải phóng phù hợp.

- Tăng số lượng mũi tên, kích thước board, mật độ và độ uốn khúc để tạo thêm thử thách về khả năng quan sát.

- Đa dạng hóa hình dạng bàn chơi và cách bố trí mũi tên. Màn 3 và màn 4 sử dụng các hình dạng đặc biệt, trong khi màn 5 tập trung vào cấu trúc đan xen, mật độ cao và nhiều tầng phụ thuộc.


Bên cạnh đó, giới hạn ba tim khiến các thao tác sai có ảnh hưởng lớn hơn đến khả năng hoàn thành những màn chơi phức tạp. 

## 4. Nếu có thêm 1 tuần, bạn làm gì trước tiên?

Nếu có thêm một tuần, ưu tiên đầu tiên của em là kiểm chứng trải nghiệm của năm màn chơi hiện tại và cải thiện chất lượng màn chơi được tạo ra từ Level Generator.

Trong quá trình phát triển, em nhận thấy một số màn được thuật toán đánh giá có độ khó cao nhưng khi chơi thử lại tương đối đơn giản. Một số màn được sinh tự động tuy có nghiệm nhưng cách bố trí mũi tên còn lặp lại và thiếu ý đồ thiết kế.

Em sẽ tổ chức playtest với một nhóm người chơi, thu thập tỷ lệ vượt màn, thời gian hoàn thành, số lần thao tác sai và tỷ lệ bỏ cuộc để đối chiếu với kết quả đánh giá của thuật toán.

Dựa trên những kết quả đó, em sẽ điều chỉnh các tiêu chí đánh giá độ khó, cải thiện khả năng sinh màn theo Shape và Pattern, đồng thời thử nghiệm phương pháp Kishōtenketsu trong việc xây dựng tiến trình thử thách giữa các màn chơi.

Mục tiêu của em là xây dựng một quy trình sản xuất nội dung có thể mở rộng về số lượng mà vẫn duy trì được sự đa dạng và chất lượng trải nghiệm.


## Công nghệ và thư viện sử dụng

- **Game Engine:** Unity 6000.0.71f1
- **Programming Language:** C#
- **SDK:** RIPPLE Game Base v0.4.0
  – Hỗ trợ quản lý và chuyển đổi scene thông qua SceneLoader.
- **Level Studio:** Tools → Arrow Maze → Level Studio.