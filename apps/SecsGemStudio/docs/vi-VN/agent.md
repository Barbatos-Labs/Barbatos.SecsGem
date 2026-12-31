# AI agent

AI agent có thể vẽ kịch bản, cho chạy và đọc trace, trong lúc bạn nhìn thấy mọi việc trên cửa sổ. Khi đang mở,
Studio là một MCP server, nên chương trình nào biết MCP cũng làm việc với nó được.

## Kết nối

1. Mở Studio rồi mở trang **AI agent** ở phía dưới.
2. Chép câu lệnh ở đó. Với Claude Code, chỉ cần gõ một lần:

```
claude mcp add secsgem-studio -- "<folder of Studio>\SecsGemStudio.Bridge.exe"
```

3. Chép cả câu lệnh thứ hai. Nó thêm cho Claude Code một skill: bài hướng dẫn cách làm việc với Studio, có ví
   dụ chạy được.

```
robocopy "<folder of Studio>\skills" "<your folder>\.claude\skills" /E
```

Lệnh này không xóa gì đang có ở đó. Khi cài bản Studio mới, hãy chạy lại một lần.

Với chương trình khác, khai báo cũng chính tệp chạy đó làm server, và cho agent đọc tệp
`skills\secsgem-studio\SKILL.md` trong thư mục của Studio. Khi có agent kết nối, trang này hiện tên của nó.

## Nhờ việc gì?

Cứ nói như nói với một đồng nghiệp, kèm những con số quan trọng:

- “Dựng một MES và một máy khắc. Cho chạy một lô rồi chờ tới khi xong.”
- “Nếu máy không bao giờ trả lời S2F41 thì sao? Vẽ rồi chạy thử.”
- “Với Borealis, lệnh là PP-START còn event là 30021. Tạo khách hàng này giúp tôi.”
- “Kịch bản này không đạt. Đọc trace rồi cho tôi biết vì sao.”

## Bạn thấy gì?

- Mọi việc agent yêu cầu đều có một dòng ở trang **AI agent**.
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
