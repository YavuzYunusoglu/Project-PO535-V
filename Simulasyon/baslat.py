import os
import subprocess
import sys
from pathlib import Path


def main():
    print("SESSİZ FELÇ   /   Paralel oyun testi\n")
    print("1   Ayrı ajanlar için bağlantı kodları oluştur")
    print("2   Kurallı deneme botlarını çalıştır")
    print("3   Yerel dil modeliyle otomatik oyna")
    print("4   Sonuç klasörünü aç")
    option = input("\nSeçim [1]  ").strip() or "1"
    if option == "4":
        out=Path(__file__).resolve().parent/"sonuclar"
        out.mkdir(exist_ok=True)
        os.startfile(out)
        return
    if option not in ("1","2","3"):
        sys.exit("Geçersiz seçim.")
    count=input("Ajan sayısı [3]  ").strip() or "3"
    args=[sys.executable,"-X","utf8","sim.py",{"1":"serve","2":"demo","3":"run"}[option],"-n",count]
    if option=="3":
        print("Yalnız bu bilgisayarda çalışan bir sohbet sunucusuna bağlanır.")
        os.environ["SF_MODEL"]=input("Model kimliği  ").strip()
        os.environ["SF_PORT"]=input("Port [1234]  ").strip() or "1234"
        if not os.environ["SF_MODEL"] or not os.environ["SF_PORT"].isdecimal():
            sys.exit("Model kimliği ve port gerekli.")
        args.extend(["--worker","local_worker.py","--timeout","7200"])
    if option=="1":
        print("Her yeni ajana Ajan klasöründeki iki dosyayı ve yalnız kendi kodunu verin.")
        print("Bu pencere turlar bitene kadar açık kalmalı.")
    sys.exit(subprocess.call(args))


if __name__=="__main__":
    main()
