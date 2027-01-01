# AI agent

AI agent có thể vẽ kịch bản, cho chạy và đọc trace, trong lúc bạn nhìn thấy mọi việc trên cửa sổ. Khi đang mở,
Studio là một MCP server, nên chương trình nào biết MCP cũng làm việc với nó được.

## Kết nối

1. Mở Studio rồi mở trang **AI agent** ở phía dưới.
2. Chép câu lệnh ở đó. Với Claude Code, chỉ cần gõ một lần:

```
claude mcp add secsgem-studio -- "<folder of Studio>\SecsGemStudio.Bridge.exe"
```

Với chương trình khác, khai báo cũng chính tệp chạy đó làm server. Khi có agent kết nối, trang này hiện tên của nó.

## Skill đi cùng kết nối

Studio đưa cho agent một skill: bài hướng dẫn cách làm việc với Studio, có ví dụ chạy được. Skill đi qua chính kết
nối vừa tạo, nên bạn không phải tải hay chép gì, và nó luôn đúng với bản Studio đang mở.

- Claude Code từ bản 2.1.331 tự nhận skill này. Nó có thể hỏi bạn trước khi đọc. Muốn gọi thẳng, gõ
  `/secsgem-studio:secsgem-studio`. Ở một số tổ chức, quản trị viên phải bật skill qua MCP trước.
- Chương trình chưa biết skill vẫn dùng được mọi công cụ của Studio, và được chỉ chỗ đọc bài hướng dẫn này.
- Chương trình chỉ nhận skill từ thư mục thì chép `skills\secsgem-studio` trong thư mục của Studio vào đó.
- Nếu trước đây bạn đã chép skill vào `.claude\skills`, hãy xóa thư mục `secsgem-studio` ở đó. Bản chép không tự đổi
  theo Studio.

## Nhờ việc gì?

Cứ nói như nói với một đồng nghiệp, kèm những con số quan trọng:

- “Dựng một MES và một máy khắc. Cho chạy một lô rồi chờ tới khi xong.”
- “Nếu máy không bao giờ trả lời S2F41 thì sao? Vẽ rồi chạy thử.”
- “Với Borealis, lệnh là PP-START còn event là 30021. Tạo khách hàng này giúp tôi.”
- “Cho dây chuyền chạy một ca, rồi cho tôi biết lô nào bị giữ và vì sao.”
- “Kịch bản này không đạt. Đọc trace rồi cho tôi biết vì sao.”

## Bạn thấy gì?

- Mọi việc agent yêu cầu đều có một dòng ở trang **AI agent**.
- Trong lúc kịch bản chạy, bạn có thể nhờ agent làm ngay một việc: “Bật alarm trên ETCH-01 đi”. Trace ghi rõ đó là
  việc làm bằng tay, còn project không đổi gì.
- Agent cũng cho được lần chạy tạm dừng trước một bước, như bạn làm bằng F9, và bạn thấy cả chấm đỏ của nó.
- Mỗi lần agent sửa là một bước, dù sửa nhiều đến đâu, và chỗ vừa sửa sáng lên vài giây. Ctrl+Z để hoàn tác.
- Agent không ghi đè lên những gì bạn vừa sửa. Nó được báo, và phải xem lại.

## Agent được làm gì?

**Agent được phép** có ba lựa chọn: **không làm gì**, **chỉ đọc**, và **sửa project và chạy**. Chỉ bạn đổi
được mục này.

Dù chọn gì, agent cũng không gửi được gì tới máy thật, không bật được **Máy thật**, và không dừng được lần
chạy do bạn bắt đầu. Gói chỉ được lưu vào nơi bạn chọn khi Studio hỏi.

## Nếu agent không vào được

- Studio phải đang mở. Chương trình mà agent gọi chỉ dẫn đường tới Studio.
- Mỗi lúc chỉ một Studio nhận agent. Nếu mở hai cửa sổ Studio, agent ở với cửa sổ mở trước.
- Agent phải chạy trên cùng máy tính này, dưới cùng một người dùng. Studio không mở cổng nào ra mạng.
