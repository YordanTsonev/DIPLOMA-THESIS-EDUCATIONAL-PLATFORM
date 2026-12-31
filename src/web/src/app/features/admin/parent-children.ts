import { ChangeDetectionStrategy, Component, OnInit, inject, input, signal } from '@angular/core';
import { Router } from '@angular/router';
import { DeleteButtonComponent } from '../../shared/delete-button';
import { User } from '../../core/auth/auth.models';
import { Child, GuardiansService } from '../../core/school/guardians.service';
import { describeError } from '../../core/auth/problem-details';

@Component({
  selector: 'app-parent-children',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DeleteButtonComponent],
  styleUrl: './parent-children.scss',
  templateUrl: './parent-children.html',
})
export class ParentChildrenComponent implements OnInit {
  private readonly guardians = inject(GuardiansService);
  private readonly router = inject(Router);

  readonly parentUserId = input.required<string>();

  protected readonly parent = signal<User | null>(null);
  protected readonly children = signal<readonly Child[]>([]);
  protected readonly students = signal<readonly User[]>([]);
  protected readonly childToAdd = signal('');

  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly notice = signal<string | null>(null);

  async ngOnInit(): Promise<void> {
    this.loading.set(true);

    try {
      const [parent, children, students] = await Promise.all([
        this.guardians.parent(this.parentUserId()),
        this.guardians.childrenOf(this.parentUserId()),
        this.guardians.students(),
      ]);

      this.parent.set(parent);
      this.children.set(children);
      this.students.set(students);
    } catch (error) {
      this.error.set(describeError(error));
    } finally {
      this.loading.set(false);
    }
  }

  protected back(): void {
    void this.router.navigate(['/admin/users']);
  }

  protected chooseChild(event: Event): void {
    this.childToAdd.set((event.target as HTMLSelectElement).value);
  }

  protected unlinkedStudents(): readonly User[] {
    const linked = new Set(this.children().map((child) => child.studentUserId));
    return this.students().filter((student) => !linked.has(student.id));
  }

  protected async linkChild(): Promise<void> {
    const studentId = this.childToAdd();

    if (studentId === '') {
      return;
    }

    this.error.set(null);
    this.notice.set(null);

    try {
      this.children.set(await this.guardians.link(this.parentUserId(), studentId));
      this.childToAdd.set('');
      this.notice.set('Детето е свързано с родителя.');
    } catch (error) {
      this.error.set(describeError(error));
    }
  }

  protected async unlinkChild(child: Child): Promise<void> {
    this.error.set(null);
    this.notice.set(null);

    try {
      this.children.set(await this.guardians.unlink(this.parentUserId(), child.studentUserId));
      this.notice.set('Връзката е премахната.');
    } catch (error) {
      this.error.set(describeError(error));
    }
  }
}
